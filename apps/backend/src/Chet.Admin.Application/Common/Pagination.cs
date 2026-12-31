namespace Chet.Admin.Application.Common;

/// <summary>
/// 分页请求参数
/// </summary>
public class PagedRequest
{
    /// <summary>
    /// 默认每页大小
    /// </summary>
    private const int DefaultPageSize = 20;

    /// <summary>
    /// 每页大小上限
    /// </summary>
    private const int MaxPageSizeLimit = 100;

    /// <summary>
    /// 页码，从1开始，默认为1
    /// </summary>
    public int PageNumber { get; set; } = 1;

    /// <summary>
    /// 每页大小，默认为20
    /// </summary>
    public int PageSize { get; set; } = DefaultPageSize;

    /// <summary>
    /// 搜索关键字
    /// </summary>
    public string? Keyword { get; set; }

    /// <summary>
    /// 字典类型筛选（精确匹配，仅用于字典查询）
    /// </summary>
    public string? DictType { get; set; }

    /// <summary>
    /// 跳过的记录数
    /// </summary>
    public int Skip => (PageNumber - 1) * PageSize;

    /// <summary>
    /// 校验并修正分页参数
    /// </summary>
    /// <param name="maxPageSize">最大每页大小限制</param>
    public void Normalize(int maxPageSize = MaxPageSizeLimit)
    {
        if (PageNumber < 1) PageNumber = 1;
        if (PageSize < 1) PageSize = DefaultPageSize;
        if (PageSize > maxPageSize) PageSize = maxPageSize;
    }
}

/// <summary>
/// 分页元数据
/// </summary>
public class PagedMetadata
{
    /// <summary>
    /// 当前页码
    /// </summary>
    public int PageNumber { get; set; }

    /// <summary>
    /// 每页大小
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// 总记录数
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// 总页数
    /// </summary>
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);

    /// <summary>
    /// 是否有上一页
    /// </summary>
    public bool HasPreviousPage => PageNumber > 1;

    /// <summary>
    /// 是否有下一页
    /// </summary>
    public bool HasNextPage => PageNumber < TotalPages;

    /// <summary>
    /// 使用指定分页参数初始化 <see cref="PagedMetadata"/> 类的新实例
    /// </summary>
    /// <param name="pageNumber">当前页码</param>
    /// <param name="pageSize">每页大小</param>
    /// <param name="totalCount">总记录数</param>
    public PagedMetadata(int pageNumber, int pageSize, int totalCount)
    {
        PageNumber = pageNumber;
        PageSize = pageSize;
        TotalCount = totalCount;
    }
}

/// <summary>
/// 分页结果
/// </summary>
/// <typeparam name="T">数据类型</typeparam>
public class PagedResult<T>
{
    /// <summary>
    /// 当前页数据列表
    /// </summary>
    public List<T> Items { get; set; } = [];

    /// <summary>
    /// 分页元数据
    /// </summary>
    public PagedMetadata Metadata { get; set; } = null!;

    /// <summary>
    /// 初始化 <see cref="PagedResult{T}"/> 类的新实例
    /// </summary>
    public PagedResult()
    {
    }

    /// <summary>
    /// 使用指定数据列表和分页参数初始化 <see cref="PagedResult{T}"/> 类的新实例
    /// </summary>
    /// <param name="items">当前页数据列表</param>
    /// <param name="pageNumber">当前页码</param>
    /// <param name="pageSize">每页大小</param>
    /// <param name="totalCount">总记录数</param>
    public PagedResult(List<T> items, int pageNumber, int pageSize, int totalCount)
    {
        Items = items;
        Metadata = new PagedMetadata(pageNumber, pageSize, totalCount);
    }
}
