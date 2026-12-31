using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Organization.Contracts;
using Chet.Admin.Application.Modules.Organization.Dtos;
using Chet.Admin.Application.Modules.Organization.Services;
using Chet.Admin.Domain.Organization;
using Chet.Admin.Application.Common;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Organization;

/// <summary>
/// 部门服务单元测试，验证部门创建时的父部门存在性校验以及删除部门时的子部门占用校验。
/// </summary>
public sealed class DepartmentServiceTests
{
    /// <summary>
    /// 验证创建部门时指定的上级部门不存在，应抛出 <see cref="BadRequestException"/> 且不向仓储新增部门记录。
    /// </summary>
    [Fact]
    public async Task CreateDepartment_should_reject_a_missing_parent()
    {
        var repository = new Mock<IDepartmentRepository>();
        repository.Setup(item => item.GetByCodeAsync("engineering")).ReturnsAsync((DepartmentEntity?)null);
        repository.Setup(item => item.GetByIdAsync(999)).ReturnsAsync((DepartmentEntity?)null);
        var service = CreateService(repository);

        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateDepartmentAsync(new DepartmentCreateDto
        {
            Code = "engineering",
            Name = "研发部",
            ParentId = 999,
        }));

        repository.Verify(item => item.AddAsync(It.IsAny<DepartmentEntity>()), Times.Never);
    }

    /// <summary>
    /// 验证尝试删除仍存在下级子部门的部门时，应抛出 <see cref="BadRequestException"/> 且不执行删除操作。
    /// </summary>
    [Fact]
    public async Task DeleteDepartment_should_reject_a_department_with_children()
    {
        var repository = new Mock<IDepartmentRepository>();
        repository.Setup(item => item.GetByIdAsync(1)).ReturnsAsync(new DepartmentEntity { Id = 1, Name = "总部" });
        repository.Setup(item => item.GetByParentIdAsync(1)).ReturnsAsync(new[]
        {
            new DepartmentEntity { Id = 2, ParentId = 1, Name = "研发部" },
        });
        var service = CreateService(repository);

        await Assert.ThrowsAsync<BadRequestException>(() => service.DeleteDepartmentAsync(1));
        repository.Verify(item => item.Delete(It.IsAny<DepartmentEntity>()), Times.Never);
    }

    /// <summary>
    /// 使用指定部门仓储模拟创建被测 <see cref="DepartmentService"/> 实例，并预设数据范围为全部且当前用户标识为 1。
    /// </summary>
    private static DepartmentService CreateService(Mock<IDepartmentRepository> repository)
    {
        var dataScope = new Mock<IDataScopeService>();
        dataScope.Setup(item => item.ResolveAsync(It.IsAny<int>())).ReturnsAsync(DataScopeFilter.All());
        var currentUser = new Mock<ICurrentUser>();
        currentUser.SetupGet(item => item.UserId).Returns(1);
        return new DepartmentService(
            repository.Object,
            new Mock<IUnitOfWork>().Object,
            new Mock<IMapper>().Object,
            dataScope.Object,
            currentUser.Object,
            new Mock<ILogger<DepartmentService>>().Object);
    }
}
