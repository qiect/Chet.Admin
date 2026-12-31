using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Audit.Services;
using Chet.Admin.Application.Modules.Audit.Dtos;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Audit;

/// <summary>
/// 审计日志服务单元测试，验证审计日志写入失败时的异常隔离与容错行为。
/// </summary>
public sealed class AuditLogServiceTests
{
    /// <summary>
    /// 验证映射或持久化审计日志过程中抛出异常时，<c>LogAsync</c> 应吞掉异常且不向外抛出，以免影响主业务流程。
    /// </summary>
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
