using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Audit.Services;
using Chet.Admin.Application.Modules.Audit.Dtos;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Audit;

public sealed class AuditLogServiceTests
{
    [Fact]
    public async Task LogAsync_should_not_throw_when_audit_persistence_fails()
    {
        var mapper = new Mock<IMapper>();
        mapper.Setup(item => item.Map<Chet.Admin.Domain.Audit.AuditLogEntity>(It.IsAny<AuditLogDto>()))
            .Throws(new InvalidOperationException("test persistence failure"));
        var service = new AuditLogService(
            new Mock<IApplicationDbContext>().Object,
            mapper.Object,
            new Mock<IDataScopeService>().Object,
            new Mock<ICurrentUser>().Object,
            new Mock<ILogger<AuditLogService>>().Object);

        var exception = await Record.ExceptionAsync(() => service.LogAsync(new AuditLogDto()));

        Assert.Null(exception);
    }
}
