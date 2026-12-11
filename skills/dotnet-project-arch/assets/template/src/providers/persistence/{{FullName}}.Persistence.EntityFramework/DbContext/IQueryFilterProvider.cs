// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 提供租户查询过滤器所需的上下文。
/// </summary>
internal interface IQueryFilterProvider
{
    /// <summary>
    /// EF Core 租户过滤器名称常量，用于 <c>HasQueryFilter</c> 注册和 <c>IgnoreQueryFilters</c> 精确禁用。
    /// </summary>
    /// <example>
    /// 精确禁用租户过滤器（不影响其他过滤器）：
    /// <code>context.XXXXXs.IgnoreQueryFilters([IQueryFilterProvider.TenantFilterName]).ToListAsync()</code>
    /// </example>
    internal const string TenantFilterName = "TenantFilter";

    /// <summary>
    /// 获取当前租户标识；未绑定租户时不应用租户过滤。
    /// </summary>
    string? TenantId { get; }
}
