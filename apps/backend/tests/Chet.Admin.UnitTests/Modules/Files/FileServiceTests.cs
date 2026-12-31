using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Configuration;
using Chet.Admin.Application.Modules.Files.Services;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Files;

public sealed class FileServiceTests
{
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
