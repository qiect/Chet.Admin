using Chet.Admin.Application.Contracts;
using Chet.Admin.Application.Runtime.Abstractions;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.Files.Contracts.File;
using Chet.Admin.Domain.File;
using Chet.Admin.Application.Modules.Files.Dtos.File;
using Chet.Admin.Application.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Runtime.Modules.Files.Services.File;

/// <summary>
/// 文件服务实现
/// </summary>
public class FileService : IFileService
{
    private readonly IAdminDbContext _dbContext;
    private readonly ILogger<FileService> _logger;
    private readonly string _uploadDir;

    private static readonly string[] AllowedExtensions =
        { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".zip", ".rar" };
    private const long MaxFileSize = 10 * 1024 * 1024; // 10MB

    public FileService(IAdminDbContext dbContext, ILogger<FileService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
        _uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "uploads");
        if (!Directory.Exists(_uploadDir))
        {
            Directory.CreateDirectory(_uploadDir);
        }
    }

    /// <summary>
    /// 分页查询文件列表
    /// </summary>
    /// <param name="pageNumber">页码</param>
    /// <param name="pageSize">每页条数</param>
    /// <param name="keyword">搜索关键词</param>
    /// <returns>文件列表和总条数</returns>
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

        var items = entities.Select(entity => new FileDto
        {
            Id = entity.Id,
            FileName = entity.FileName,
            FilePath = entity.FilePath,
            ContentType = entity.ContentType,
            FileSize = entity.FileSize,
            UploaderId = entity.UploaderId,
            CreatedAt = entity.CreatedAt,
        }).ToList();

        return (items, total);
    }

    /// <summary>
    /// 上传文件
    /// </summary>
    /// <param name="content">文件内容流</param>
    /// <param name="fileName">原始文件名</param>
    /// <param name="contentType">文件内容类型</param>
    /// <param name="length">文件长度</param>
    /// <param name="uploaderId">上传者ID，可为空</param>
    /// <returns>文件数据传输对象</returns>
    public async Task<FileDto> UploadAsync(Stream content, string fileName, string contentType, long length, int? uploaderId, CancellationToken cancellationToken = default)
    {
        if (length > MaxFileSize)
            throw new BadRequestException("文件大小不能超过10MB");

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new BadRequestException("不支持的文件类型");

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(_uploadDir, storedName);

        await using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await content.CopyToAsync(stream, cancellationToken);
        }

        var entity = new FileEntity
        {
            FileName = fileName,
            StoredName = storedName,
            FilePath = $"uploads/{storedName}",
            ContentType = contentType,
            FileSize = length,
            UploaderId = uploaderId,
        };

        _dbContext.Files.Add(entity);
        await _dbContext.SaveChangesAsync();

        return new FileDto
        {
            Id = entity.Id,
            FileName = entity.FileName,
            FilePath = entity.FilePath,
            ContentType = entity.ContentType,
            FileSize = entity.FileSize,
            UploaderId = entity.UploaderId,
            CreatedAt = entity.CreatedAt,
        };
    }

    /// <summary>
    /// 根据ID获取文件信息
    /// </summary>
    /// <param name="id">文件ID</param>
    /// <returns>文件数据传输对象，不存在时返回null</returns>
    public async Task<FileDto?> GetByIdAsync(int id)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        if (entity == null) return null;
        return new FileDto
        {
            Id = entity.Id,
            FileName = entity.FileName,
            FilePath = entity.FilePath,
            ContentType = entity.ContentType,
            FileSize = entity.FileSize,
            UploaderId = entity.UploaderId,
            CreatedAt = entity.CreatedAt,
        };
    }

    /// <summary>
    /// 下载文件
    /// </summary>
    /// <param name="id">文件ID</param>
    /// <returns>包含文件数据、内容类型和文件名的元组，不存在时返回null</returns>
    public async Task<(byte[] Data, string ContentType, string FileName)?> DownloadAsync(int id)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        if (entity == null) return null;

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), entity.FilePath);
        if (!global::System.IO.File.Exists(fullPath)) return null;

        var data = await global::System.IO.File.ReadAllBytesAsync(fullPath);
        return (data, entity.ContentType, entity.FileName);
    }

    /// <summary>
    /// 删除文件（同时删除物理文件和数据库记录）
    /// </summary>
    /// <param name="id">文件ID</param>
    public async Task DeleteAsync(int id)
    {
        var entity = await _dbContext.Files.FirstOrDefaultAsync(f => f.Id == id);
        if (entity == null) throw new NotFoundException(nameof(FileEntity), id);

        var fullPath = Path.Combine(Directory.GetCurrentDirectory(), entity.FilePath);
        if (global::System.IO.File.Exists(fullPath))
        {
            global::System.IO.File.Delete(fullPath);
        }

        _dbContext.Files.Remove(entity);
        await _dbContext.SaveChangesAsync();
    }
}
