using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.Authorization.Contracts;
using Chet.Admin.Application.Modules.Authorization.Dtos;
using Chet.Admin.Application.Modules.Authorization.Services;
using Chet.Admin.Domain.Identity;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.Authorization;

/// <summary>
/// 菜单服务单元测试，验证菜单查询服务对仓储查询结果与对象映射的协同处理。
/// </summary>
public sealed class MenuServiceTests
{
    /// <summary>
    /// 验证 <c>GetAllMenusAsync</c> 从仓储读取全部菜单后，应委托映射器转换为菜单 DTO 集合并保留各菜单的路径信息。
    /// </summary>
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
