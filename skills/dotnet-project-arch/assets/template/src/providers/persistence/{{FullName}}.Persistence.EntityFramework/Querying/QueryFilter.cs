// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// EF Core 动态查询过滤条件容器。
/// </summary>
/// <typeparam name="T">目标实体类型。</typeparam>
public class QueryFilter<T>
{
    /// <summary>
    /// 获取或设置字符串模糊匹配（LIKE）过滤条件集合；集合内多个条件之间使用逻辑与（AND）连接。
    /// </summary>
    public Dictionary<Expression<Func<T, string?>>, StringValueLikePattern> StringLikeFilters { get; set; } = [];

    /// <summary>
    /// 获取字符串多列模糊匹配分组集合；每个分组内的条件使用逻辑或（OR）连接，不同分组之间使用逻辑与（AND）连接。
    /// </summary>
    public IList<Dictionary<Expression<Func<T, string?>>, StringValueLikePattern>> StringLikeAnyGroups { get; } = [];

    /// <summary>
    /// 获取或设置精确匹配（等于）过滤条件集合；值为 <see langword="null"/> 时忽略该条件。
    /// </summary>
    public Dictionary<Expression<Func<T, object>>, object?> ExactMatchFilters { get; set; } = [];

    /// <summary>
    /// 获取或设置闭区间范围匹配（大于等于 <c>Min</c> 且小于等于 <c>Max</c>）过滤条件集合；端点为 <see langword="null"/> 时忽略对应边界。
    /// </summary>
    public Dictionary<Expression<Func<T, object>>, (object? Min, object? Max)> RangeFilters { get; set; } = [];
}
