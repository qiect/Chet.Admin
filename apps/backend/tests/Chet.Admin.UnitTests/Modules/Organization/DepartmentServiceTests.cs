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

public sealed class DepartmentServiceTests
{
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
