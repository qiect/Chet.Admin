using Chet.Admin.Application.Abstractions;
using Chet.Admin.Application.Modules.SystemSettings.Contracts;
using Chet.Admin.Application.Modules.SystemSettings.Dtos;
using Chet.Admin.Application.Modules.SystemSettings.Services;
using Chet.Admin.Domain.SystemSettings;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.SystemSettings;

/// <summary>
/// 数据字典服务单元测试，验证按字典类型查询字典项时的仓储调用与 DTO 映射行为。
/// </summary>
public sealed class DictionaryServiceTests
{
    /// <summary>
    /// 验证按字典类型查询字典项时应调用仓储一次，并返回经映射器转换的字典 DTO 集合且保留字典值。
    /// </summary>
    [Fact]
    public async Task GetByDictType_should_return_mapped_dictionary_items()
    {
        var repository = new Mock<IDictionaryRepository>();
        var entities = new[]
        {
            new DictionaryEntity { Id = 1, DictType = "gender", Label = "男", Value = "M" },
        };
        var expected = new[]
        {
            new DictionaryDto { Id = 1, DictType = "gender", Label = "男", Value = "M" },
        };
        repository.Setup(item => item.GetByDictTypeAsync("gender")).ReturnsAsync(entities);

        var mapper = new Mock<IMapper>();
        mapper.Setup(item => item.Map<IEnumerable<DictionaryDto>>(entities)).Returns(expected);
        var service = new DictionaryService(
            repository.Object,
            new Mock<IUnitOfWork>().Object,
            mapper.Object,
            new Mock<ILogger<DictionaryService>>().Object);

        var result = await service.GetByDictTypeAsync("gender");

        Assert.Single(result);
        Assert.Equal("M", result.Single().Value);
        repository.Verify(item => item.GetByDictTypeAsync("gender"), Times.Once);
    }
}
