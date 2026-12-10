// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 分页查询结果，包含当前页数据和页码信息。
/// </summary>
/// <typeparam name="T">单条数据项的类型。</typeparam>
/// <param name="items">当前页的数据项。</param>
/// <param name="totalCount">满足查询条件的总记录数。</param>
/// <param name="pageNumber">当前页码，从 1 开始；空结果占位为 0。</param>
/// <param name="pageSize">每页大小，默认为 20。</param>
public sealed class PagedResult<T>(IEnumerable<T> items, int totalCount, int pageNumber, int pageSize = Constants.PageSize)
{
    /// <summary>
    /// 初始化一个没有数据的分页结果。
    /// </summary>
    public PagedResult() : this([], 0, 0) { }

    /// <summary>
    /// 获取当前页的数据项。
    /// </summary>
    public IEnumerable<T> Items { get; init; } = items;

    /// <summary>
    /// 获取满足查询条件的总记录数。
    /// </summary>
    public int TotalCount { get; init; } = totalCount;

    /// <summary>
    /// 获取当前页码。
    /// </summary>
    public int PageNumber { get; init; } = pageNumber;

    /// <summary>
    /// 获取每页大小。
    /// </summary>
    public int PageSize { get; init; } = pageSize;

    /// <summary>
    /// 获取总页数，按总记录数除以每页大小后向上取整。
    /// </summary>
    /// <exception cref="ArgumentException">每页大小小于或等于 0。</exception>
    public int TotalPages => this.PageSize <= 0
        ? throw new ArgumentException("无效的页面大小。", nameof(this.PageSize))
        : (int)Math.Ceiling(this.TotalCount / (double)this.PageSize);

    /// <summary>
    /// 获取当前页之前是否还有页。
    /// </summary>
    public bool HasPreviousPage => this.PageNumber > 1;

    /// <summary>
    /// 获取当前页之后是否还有页。
    /// </summary>
    public bool HasNextPage => this.PageNumber < this.TotalPages;
}
