// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 数据库迁移结果。
/// </summary>
public sealed class DatabaseMigrationResult
{
    /// <summary>
    /// 获取数据库是否在本次迁移期间创建。
    /// </summary>
    public bool DatabaseCreated { get; init; }

    /// <summary>
    /// 获取执行前是否没有待应用的迁移。
    /// </summary>
    public bool IsUpToDate { get; init; }

    /// <summary>
    /// 获取本次执行后新增的迁移标识列表。
    /// </summary>
    public IReadOnlyList<string> AppliedMigrations { get; init; } = [];

    /// <summary>
    /// 获取执行后数据库中已应用的迁移总数。
    /// </summary>
    public int TotalAppliedInDatabase { get; init; }

    /// <summary>
    /// 获取本次迁移执行的种子数据初始化结果。
    /// </summary>
    public DatabaseSeedResult SeedResult { get; init; } = new();
}
