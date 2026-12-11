// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.WebApi.Controllers.{{ApiVersionNs}};

/// <summary>
/// 表示通用的分页 API 响应结构。
/// </summary>
/// <typeparam name="TItemResponse">列表项响应类型。</typeparam>
/// <param name="Items">当前页数据集合。</param>
/// <param name="TotalCount">总记录数。</param>
/// <param name="PageNumber">当前页码。</param>
/// <param name="PageSize">每页记录数。</param>
public sealed record PagedResponse<TItemResponse>(
    IReadOnlyList<TItemResponse> Items,
    int TotalCount,
    int PageNumber,
    int PageSize);
