using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Application.Modules.Authorization.Services;
using Chet.Admin.Domain.Identity;
using Chet.Admin.Application.Common;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Authorization;

/// <summary>
/// 角色服务单元测试，验证角色创建时的编码唯一性校验以及删除不存在角色时的异常处理。
/// </summary>
public sealed class RoleServiceTests
{
    /// <summary>
    /// 验证创建角色时若角色编码已存在，应抛出 <see cref="BadRequestException"/> 且不向仓储写入新角色。
    /// </summary>
    [Fact]
    public async Task CreateRole_should_reject_duplicate_role_code()
    {
        var roleRepository = new Mock<IRoleRepository>();
        roleRepository.Setup(repository => repository.GetByCodeAsync("admin"))
            .ReturnsAsync(new RoleEntity { Id = 1, Code = "admin" });
        var service = CreateService(roleRepository);

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateRoleAsync(new RoleCreateDto
        {
            Code = "admin",
            Name = "管理员",
        }));

        roleRepository.Verify(repository => repository.AddAsync(It.IsAny<RoleEntity>()), Times.Never);
    }

    /// <summary>
    /// 验证删除不存在的角色（标识 404）时应抛出 <see cref="NotFoundException"/>。
    /// </summary>
    [Fact]
    public async Task DeleteRole_should_reject_a_missing_role()
    {
        var roleRepository = new Mock<IRoleRepository>();
        roleRepository.Setup(repository => repository.GetByIdAsync(404)).ReturnsAsync((RoleEntity?)null);
        var service = CreateService(roleRepository);

        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteRoleAsync(404));
    }

    /// <summary>
    /// 使用仅配置角色仓储行为的模拟依赖创建被测 <see cref="RoleService"/> 实例。
    /// </summary>
    private static RoleService CreateService(Mock<IRoleRepository> roleRepository) => new(
        roleRepository.Object,
        new Mock<IMenuRepository>().Object,
        new Mock<IUnitOfWork>().Object,
        new Mock<IMapper>().Object,
        new Mock<ILogger<RoleService>>().Object);
}
