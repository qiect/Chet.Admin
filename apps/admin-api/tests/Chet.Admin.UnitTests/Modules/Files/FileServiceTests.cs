using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Files.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Files;

/// <summary>
/// 文件服务单元测试，验证文件上传时的大小上限与扩展名白名单等安全校验逻辑。
/// </summary>
public sealed class FileServiceTests
{
    /// <summary>
    /// 验证上传文件大小超过 10 MB 上限时，<c>UploadAsync</c> 应抛出 <see cref="Chet.Admin.Application.Common.BadRequestException"/> 拒绝上传。
    /// </summary>
    [Fact]
    public async Task UploadAsync_should_reject_files_over_the_size_limit()
    {
        var service = new FileService(
            new Mock<IApplicationDbContext>().Object,
            new AppSettings(),
            new Mock<ILogger<FileService>>().Object);

        await Assert.ThrowsAsync<Chet.Admin.Application.Common.BadRequestException>(() =>
            service.UploadAsync(Stream.Null, "large.txt", "text/plain", 10 * 1024 * 1024 + 1, null));
    }

    /// <summary>
    /// 验证上传不在白名单内的扩展名（如 <c>.exe</c>）时，<c>UploadAsync</c> 应抛出 <see cref="Chet.Admin.Application.Common.BadRequestException"/> 拒绝上传。
    /// </summary>
    [Fact]
    public async Task UploadAsync_should_reject_unsupported_extensions()
    {
        var service = new FileService(
            new Mock<IApplicationDbContext>().Object,
            new AppSettings(),
            new Mock<ILogger<FileService>>().Object);

        await Assert.ThrowsAsync<Chet.Admin.Application.Common.BadRequestException>(() =>
            service.UploadAsync(Stream.Null, "malware.exe", "application/octet-stream", 10, null));
    }
}
