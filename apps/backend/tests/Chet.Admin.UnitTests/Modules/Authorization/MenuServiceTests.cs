using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.Authorization.Contracts.Menu;
using Chet.Admin.Application.Modules.Authorization.Dtos.Menu;
using Chet.Admin.Application.Runtime.Modules.Authorization.Services.Menu;
using Chet.Admin.Domain.Menu;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Authorization;

public sealed class MenuServiceTests
{
    [Fact]
    public async Task GetAllMenus_should_map_repository_results()
    {
        var repository = new Mock<IMenuRepository>();
        var entities = new[] { new MenuEntity { Id = 1, Name = "用户管理", Path = "/system/user" } };
        var expected = new[] { new MenuDto { Id = 1, Name = "用户管理", Path = "/system/user" } };
        repository.Setup(item => item.GetAllAsync()).ReturnsAsync(entities);

        var mapper = new Mock<IMapper>();
        mapper.Setup(item => item.Map<IEnumerable<MenuDto>>(entities)).Returns(expected);
        var service = new MenuService(
            repository.Object,
            new Mock<IUnitOfWork>().Object,
            mapper.Object,
            new Mock<ILogger<MenuService>>().Object);

        var result = await service.GetAllMenusAsync();

        Assert.Single(result);
        Assert.Equal("/system/user", result.Single().Path);
    }
}
