using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.Organization.Contracts.Department;
using Chet.Admin.Application.Modules.Organization.Dtos.Department;
using Chet.Admin.Application.Runtime.Modules.Organization.Services.Department;
using Chet.Admin.Domain.Department;
using Chet.Admin.Application.Shared;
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

    private static DepartmentService CreateService(Mock<IDepartmentRepository> repository) => new(
        repository.Object,
        new Mock<IUnitOfWork>().Object,
        new Mock<IMapper>().Object,
        new Mock<ILogger<DepartmentService>>().Object);
}
