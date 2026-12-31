using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Files.Contracts;
using Chet.Admin.Application.Modules.Files.Dtos;
using Chet.Admin.Domain.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Files.Services;

/// <summary>
/// 文件服务实现，负责文件的上传校验、分页查询、下载与删除。
/// </summary>
/// <remarks>
/// 上传仅允许扩展名白名单内的文件，校验大小上限与文件头签名；物理文件存放在配置的上传目录中，
/// 数据库仅保存文件元数据。删除时先删除物理文件再移除数据库记录。
/// </remarks>
public class FileService : IFileService
{
    /// <summary>
    /// 单个文件允许的最大字节数（10 MB）
    /// </summary>
    private const long MaxFileSize = 10 * 1024 * 1024;

    /// <summary>
    /// 允许上传的文件扩展名白名单，映射到规范的内容类型与文件头签名校验类型
    /// </summary>
    private static readonly Dictionary<string, (string ContentType, string SignatureKind)> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = ("image/jpeg", "jpeg"),
        [".jpeg"] = ("image/jpeg", "jpeg"),
        [".png"] = ("image/png", "png"),
        [".gif"] = ("image/gif", "gif"),
        [".bmp"] = ("image/bmp", "bmp"),
        [".pdf"] = ("application/pdf", "pdf"),
        [".doc"] = ("application/msword", "ole"),
        [".xls"] = ("application/vnd.ms-excel", "ole"),
        [".ppt"] = ("application/vnd.ms-powerpoint", "ole"),
        [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "zip"),
        [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "zip"),
        [".pptx"] = ("application/vnd.openxmlformats-officedocument.presentationml.presentation", "zip"),
        [".txt"] = ("text/plain", "text"),
        [".zip"] = ("application/zip", "zip"),
        [".rar"] = ("application/vnd.rar", "rar"),
    };

    /// <summary>
    /// 应用数据库上下文
    /// </summary>
    private readonly IApplicationDbContext _dbContext;

    /// <summary>
    /// 日志记录器
    /// </summary>
    private readonly ILogger<FileService> _logger;

    /// <summary>
    /// 上传文件存储目录的绝对路径
    /// </summary>
    private readonly string _uploadDir;

    /// <summary>
    /// 初始化文件服务，解析上传目录的绝对路径并在目录不存在时自动创建
    /// </summary>
    /// <param name="dbContext">应用数据库上下文</param>
    /// <param name="appSettings">应用配置，用于读取上传目录设置；未配置时使用 data/uploads</param>
    /// <param name="logger">日志记录器</param>
    public FileService(IApplicationDbContext dbContext, AppSettings appSettings, ILogger<FileService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
        var configuredPath = appSettings.Storage?.UploadsPath ?? "data/uploads";
        _uploadDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), configuredPath));
        if (!Directory.Exists(_uploadDir))
        {
            Directory.CreateDirectory(_uploadDir);
        }
    }

    /// <summary>
    /// 分页查询文件列表，可按文件名关键字模糊筛选，结果按创建时间倒序返回。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始</param>
    /// <param name="pageSize">每页大小</param>
    /// <param name="keyword">文件名搜索关键字，为空时不做筛选</param>
    /// <returns>当前页文件列表及符合条件的总记录数</returns>
    public async Task<(List<FileDto> items, int total)> GetListAsync(int pageNumber, int pageSize, string? keyword)
    {
        var query = _dbContext.Files.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(f => f.FileName.Contains(keyword));
        }

        var total = await query.CountAsync();
        var entities = await query
            .OrderByDescending(f => f.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (entities.Select(ToDto).ToList(), total);
    }

    /// <summary>
    /// 上传文件：校验大小、扩展名白名单与文件头签名后，以 GUID 重命名保存物理文件并写入文件元数据。
    /// </summary>
    /// <param name="content">文件内容流</param>
    /// <param name="fileName">原始文件名，仅保留文件名部分以防止路径穿越</param>
    /// <param name="contentType">客户端声明的文件内容类型；当前实现以扩展名白名单推导的内容类型为准</param>
    /// <param name="length">客户端声明的文件长度（字节），用于快速校验与预分配缓冲区</param>
    /// <param name="uploaderId">上传者用户 ID，可为空</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>保存后的文件信息</returns>
    /// <exception cref="BadRequestException">文件大小为 0、超过 10 MB、扩展名不在白名单内、实际大小超限或文件内容与扩展名不匹配时抛出</exception>
    public async Task<FileDto> UploadAsync(Stream content, string fileName, string contentType, long length, int? uploaderId, CancellationToken cancellationToken = default)
    {
        if (length > MaxFileSize)
            throw new BadRequestException("文件大小不能超过10MB");
        if (length <= 0)
            throw new BadRequestException("文件内容不能为空");

        var sanitizedName = Path.GetFileName(fileName);
        var extension = Path.GetExtension(sanitizedName).ToLowerInvariant();
        if (!AllowedExtensions.TryGetValue(extension, out var fileType))
            throw new BadRequestException("不支持的文件类型");

        using var buffer = new MemoryStream((int)length);
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > MaxFileSize)
            throw new BadRequestException("文件大小不能超过10MB");

        var bytes = buffer.ToArray();
        if (!MatchesSignature(bytes, fileType.SignatureKind))
            throw new BadRequestException("文件内容与扩展名不匹配");

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(_uploadDir, storedName);
        await File.WriteAllBytesAsync(filePath, bytes, cancellationToken);

        var entity = new FileEntity
        {
            FileName = sanitizedName,
            StoredName = storedName,
            FilePath = $"uploads/{storedName}",
            ContentType = fileType.ContentType,
            FileSize = bytes.Length,
            UploaderId = uploaderId,
        };

        _dbContext.Files.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    /// <summary>
    /// 根据文件 ID 获取文件元数据
    /// </summary>
    /// <param name="id">文件 ID</param>
    /// <returns>文件信息，记录不存在时返回 null</returns>
    public async Task<FileDto?> GetByIdAsync(int id)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        return entity == null ? null : ToDto(entity);
    }

    /// <summary>
    /// 根据文件 ID 下载文件，读取磁盘上的完整文件内容。
    /// </summary>
    /// <param name="id">文件 ID</param>
    /// <returns>包含文件字节内容、内容类型与原始文件名的元组；记录不存在或物理文件缺失时返回 null</returns>
    public async Task<(byte[] Data, string ContentType, string FileName)?> DownloadAsync(int id)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        if (entity == null) return null;

        var fullPath = Path.Combine(_uploadDir, entity.StoredName);
        if (!File.Exists(fullPath)) return null;

        var data = await File.ReadAllBytesAsync(fullPath);
        return (data, entity.ContentType, entity.FileName);
    }

    /// <summary>
    /// 删除文件：物理文件存在时先删除磁盘文件，再移除数据库记录。
    /// </summary>
    /// <param name="id">文件 ID</param>
    /// <exception cref="NotFoundException">文件记录不存在时抛出</exception>
    public async Task DeleteAsync(int id)
    {
        var entity = await _dbContext.Files.FirstOrDefaultAsync(f => f.Id == id);
        if (entity == null) throw new NotFoundException(nameof(FileEntity), id);

        var fullPath = Path.Combine(_uploadDir, entity.StoredName);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        _dbContext.Files.Remove(entity);
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// 将文件实体转换为数据传输对象
    /// </summary>
    /// <param name="entity">文件实体</param>
    /// <returns>文件 DTO</returns>
    private static FileDto ToDto(FileEntity entity) => new()
    {
        Id = entity.Id,
        FileName = entity.FileName,
        FilePath = entity.FilePath,
        ContentType = entity.ContentType,
        FileSize = entity.FileSize,
        UploaderId = entity.UploaderId,
        CreatedAt = entity.CreatedAt,
    };

    /// <summary>
    /// 校验文件内容是否与声明的签名类型匹配，通过文件头魔数识别常见格式；文本文件要求不包含 NUL 字节。
    /// </summary>
    /// <param name="bytes">文件字节内容</param>
    /// <param name="signatureKind">签名校验类型，如 jpeg、png、pdf、zip、rar、ole、text 等</param>
    /// <returns>内容与签名类型匹配返回 true；长度不足、类型未知或不匹配返回 false</returns>
    private static bool MatchesSignature(byte[] bytes, string signatureKind)
    {
        return signatureKind switch
        {
            "jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            "png" => bytes.Length >= 4 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            "gif" => bytes.Length >= 4 && bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == '8',
            "bmp" => bytes.Length >= 2 && bytes[0] == 0x42 && bytes[1] == 0x4D,
            "pdf" => bytes.Length >= 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46,
            "zip" => bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && (bytes[2] == 0x03 || bytes[2] == 0x05 || bytes[2] == 0x07),
            "rar" => bytes.Length >= 4 && bytes[0] == 0x52 && bytes[1] == 0x61 && bytes[2] == 0x72 && bytes[3] == 0x21,
            "ole" => bytes.Length >= 4 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0,
            "text" => Array.IndexOf(bytes, (byte)0) < 0,
            _ => false,
        };
    }
}
