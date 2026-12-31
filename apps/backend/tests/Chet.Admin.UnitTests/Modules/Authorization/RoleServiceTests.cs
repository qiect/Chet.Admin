using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.Authorization.Contracts.Menu;
using Chet.Admin.Application.Modules.Authorization.Contracts.Role;
using Chet.Admin.Application.Modules.Authorization.Dtos.Role;
using Chet.Admin.Application.Runtime.Modules.Authorization.Services.Role;
using Chet.Admin.Domain.Role;
using Chet.Admin.Application.Shared;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Authorization;

public sealed class RoleServiceTests
{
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

    [Fact]
    public async Task DeleteRole_should_reject_a_missing_role()
    {
        var roleRepository = new Mock<IRoleRepository>();
        roleRepository.Setup(repository => repository.GetByIdAsync(404)).ReturnsAsync((RoleEntity?)null);
        var service = CreateService(roleRepository);

        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteRoleAsync(404));
    }

    private static RoleService CreateService(Mock<IRoleRepository> roleRepository) => new(
        roleRepository.Object,
        new Mock<IMenuRepository>().Object,
        new Mock<IUnitOfWork>().Object,
        new Mock<IMapper>().Object,
        new Mock<ILogger<RoleService>>().Object);
}
