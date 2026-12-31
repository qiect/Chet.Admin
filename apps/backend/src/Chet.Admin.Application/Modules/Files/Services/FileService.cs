using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Common;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Files.Contracts;
using Chet.Admin.Application.Modules.Files.Dtos;
using Chet.Admin.Domain.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Application.Modules.Files.Services;

public class FileService : IFileService
{
    private const long MaxFileSize = 10 * 1024 * 1024;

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

    private readonly IApplicationDbContext _dbContext;
    private readonly ILogger<FileService> _logger;
    private readonly string _uploadDir;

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

    public async Task<FileDto?> GetByIdAsync(int id)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        return entity == null ? null : ToDto(entity);
    }

    public async Task<(byte[] Data, string ContentType, string FileName)?> DownloadAsync(int id)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id);
        if (entity == null) return null;

        var fullPath = Path.Combine(_uploadDir, entity.StoredName);
        if (!File.Exists(fullPath)) return null;

        var data = await File.ReadAllBytesAsync(fullPath);
        return (data, entity.ContentType, entity.FileName);
    }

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
