using Chet.Admin.Application.Abstractions;
using Mapster;

namespace Chet.Admin.Application.Mappings;

/// <summary>
/// 基于 Mapster 的映射实现。
/// </summary>
public sealed class MapsterObjectMapper : IMapper
{
    /// <summary>
    /// Mapster 映射配置，定义类型转换规则与空值忽略策略
    /// </summary>
    private readonly TypeAdapterConfig _config;

    /// <summary>
    /// 初始化基于 Mapster 的映射器
    /// </summary>
    /// <param name="config">Mapster 映射配置实例</param>
    public MapsterObjectMapper(TypeAdapterConfig config)
    {
        _config = config;
    }

    /// <summary>
    /// 将源对象按运行时类型映射为目标类型
    /// </summary>
    /// <typeparam name="TDestination">目标类型</typeparam>
    /// <param name="source">源对象，不能为 null</param>
    /// <returns>映射后的目标类型实例</returns>
    /// <exception cref="ArgumentNullException">当 <paramref name="source"/> 为 null 时抛出</exception>
    /// <exception cref="InvalidOperationException">当映射结果为 null 时抛出</exception>
    public TDestination Map<TDestination>(object source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mapped = TypeAdapter.Adapt(source, source.GetType(), typeof(TDestination), _config);
        return mapped is null
            ? throw new InvalidOperationException($"无法将 {source.GetType().FullName} 映射为 {typeof(TDestination).FullName}")
            : (TDestination)mapped;
    }

    /// <summary>
    /// 将源对象映射为新的目标类型实例
    /// </summary>
    /// <typeparam name="TSource">源类型</typeparam>
    /// <typeparam name="TDestination">目标类型</typeparam>
    /// <param name="source">源对象，不能为 null</param>
    /// <returns>映射后的目标类型实例</returns>
    /// <exception cref="ArgumentNullException">当 <paramref name="source"/> 为 null 时抛出</exception>
    public TDestination Map<TSource, TDestination>(TSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Adapt<TSource, TDestination>(_config);
    }

    /// <summary>
    /// 将源对象映射到已有的目标对象实例
    /// </summary>
    /// <typeparam name="TSource">源类型</typeparam>
    /// <typeparam name="TDestination">目标类型</typeparam>
    /// <param name="source">源对象，不能为 null</param>
    /// <param name="destination">目标对象实例，不能为 null</param>
    /// <returns>映射更新后的目标对象实例</returns>
    /// <exception cref="ArgumentNullException">当 <paramref name="source"/> 或 <paramref name="destination"/> 为 null 时抛出</exception>
    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return source.Adapt(destination, _config)!;
    }
}
