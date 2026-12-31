using Chet.Admin.Application.Mappings;
using Chet.Admin.Application.Runtime.Contracts;
using Chet.Admin.Application.Modules.SystemSettings.Contracts.Dictionary;
using Chet.Admin.Application.Modules.SystemSettings.Dtos.Dictionary;
using Chet.Admin.Application.Runtime.Modules.SystemSettings.Services.Dictionary;
using Chet.Admin.Domain.Dictionary;
using Microsoft.Extensions.Logging;
using Moq;

namespace Chet.Admin.UnitTests.Modules.SystemSettings;

public sealed class DictionaryServiceTests
{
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
