// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 种子数据初始化结果。
/// </summary>
public sealed class DatabaseSeedResult
{
    /// <summary>
    /// 获取各表的种子数据初始化结果。
    /// </summary>
    public IReadOnlyList<DataTableSeedResult> Tables { get; init; } = [];
}
