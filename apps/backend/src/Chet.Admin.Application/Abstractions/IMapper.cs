namespace Chet.Admin.Application.Abstractions;

/// <summary>
/// 应用层对象映射端口。
/// </summary>
public interface IMapper
{
    TDestination Map<TDestination>(object source);
    TDestination Map<TSource, TDestination>(TSource source);
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);
}
