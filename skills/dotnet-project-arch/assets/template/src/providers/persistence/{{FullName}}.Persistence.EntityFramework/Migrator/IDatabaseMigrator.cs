// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 定义持久化 Provider 的数据库迁移能力。
/// </summary>
public interface IDatabaseMigrator
{
    /// <summary>
    /// 应用所选 Provider 的数据库迁移，并执行种子数据回调。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>数据库迁移结果。</returns>
    Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default);
}
