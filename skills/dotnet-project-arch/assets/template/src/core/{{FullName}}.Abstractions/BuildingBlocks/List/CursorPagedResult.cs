// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 游标分页查询结果，包含当前页数据和继续查询所需的位置。
/// </summary>
/// <typeparam name="T">单条数据项的类型。</typeparam>
public sealed class CursorPagedResult<T>
{
    /// <summary>
    /// 获取当前页的数据项。
    /// </summary>
    public IReadOnlyList<T> Items { get; init; } = [];

    /// <summary>
    /// 获取下一页的游标，由查询方确定；为 <see langword="null"/> 表示没有下一页。
    /// </summary>
    public string? NextCursor { get; init; }

    /// <summary>
    /// 获取是否还有下一页。
    /// </summary>
    public bool HasMore => this.NextCursor is not null;
}
