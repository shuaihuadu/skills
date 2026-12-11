// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 单张表的种子数据初始化结果。
/// </summary>
public sealed class DataTableSeedResult
{
    /// <summary>
    /// 获取表名。
    /// </summary>
    public string TableName { get; init; } = string.Empty;

    /// <summary>
    /// 获取本次写入的记录数，跳过时为零。
    /// </summary>
    public int RecordCount { get; init; }

    /// <summary>
    /// 获取是否因所需数据均已存在而跳过写入。
    /// </summary>
    public bool Skipped { get; init; }
}
