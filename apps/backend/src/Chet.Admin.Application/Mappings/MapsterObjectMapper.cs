using Chet.Admin.Application.Abstractions;
using Mapster;

namespace Chet.Admin.Application.Mappings;

/// <summary>
/// 基于 Mapster 的映射实现。
/// </summary>
public sealed class MapsterObjectMapper : IMapper
{
    private readonly TypeAdapterConfig _config;

    public MapsterObjectMapper(TypeAdapterConfig config)
    {
        _config = config;
    }

    public TDestination Map<TDestination>(object source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mapped = TypeAdapter.Adapt(source, source.GetType(), typeof(TDestination), _config);
        return mapped is null
            ? throw new InvalidOperationException($"无法将 {source.GetType().FullName} 映射为 {typeof(TDestination).FullName}")
            : (TDestination)mapped;
    }

    public TDestination Map<TSource, TDestination>(TSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Adapt<TSource, TDestination>(_config);
    }

    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return source.Adapt(destination, _config)!;
    }
}
