// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 执行所选持久化 Provider 的数据库迁移及模块种子数据初始化。
/// </summary>
/// <param name="seedDataContributors">由迁移宿主注册的种子数据贡献者。</param>
/// <param name="logger">迁移日志记录器。</param>
/// <param name="databaseMigrator">所选持久化 Provider 的迁移器，未注册时为 null。</param>
public sealed class DatabaseMigrationExecutor(
    IEnumerable<IDatabaseSeedDataContributor> seedDataContributors,
    ILogger<DatabaseMigrationExecutor> logger,
    IDatabaseMigrator? databaseMigrator = null)
{
    /// <summary>
    /// 执行所选 Provider 的数据库迁移，随后按注册顺序初始化模块种子数据。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>数据库迁移及种子数据初始化结果。</returns>
    /// <exception cref="InvalidOperationException">未注册迁移器，或所选 Provider 不包含任何数据库迁移。</exception>
    public async Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
    {
        if (databaseMigrator is null)
        {
            logger.LogError("未注册 IDbMigrator，无法执行数据库迁移。");
            throw new InvalidOperationException("IDbMigrator is not registered. Cannot perform database migration.");
        }

        string migratorName = databaseMigrator.GetType().Name;
        logger.LogInformation("使用 {MigratorName} 执行数据库迁移。", migratorName);
        try
        {
            DatabaseMigrationResult migration = await databaseMigrator.MigrateAsync(cancellationToken).ConfigureAwait(false);
            logger.LogInformation("{MigratorName} 已完成数据库迁移。", migratorName);

            return await this.InitializeContributedDataAsync(migration, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError("数据库迁移或模块种子数据初始化失败（迁移器：{MigratorName}）：{ErrorType}。", migratorName, exception.GetType().Name);
            throw;
        }
    }

    private async Task<DatabaseMigrationResult> InitializeContributedDataAsync(DatabaseMigrationResult migration, CancellationToken cancellationToken = default)
    {
        List<DataTableSeedResult> tables = [.. migration.SeedResult.Tables];
        bool hasContributors = false;
        foreach (IDatabaseSeedDataContributor contributor in seedDataContributors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            hasContributors = true;
            string contributorName = contributor.GetType().Name;
            logger.LogInformation("开始执行模块种子数据贡献者 {ContributorName}。", contributorName);
            IReadOnlyList<DataTableSeedResult> results = await contributor.SeedAsync(cancellationToken).ConfigureAwait(false);
            tables.AddRange(results);
            logger.LogInformation("模块种子数据贡献者 {ContributorName} 已完成，返回 {TableResultCount} 条表级结果。", contributorName, results.Count);
        }

        if (!hasContributors)
        {
            logger.LogInformation("未注册模块种子数据贡献者，跳过模块种子数据初始化。");
            return migration;
        }

        if (tables.Count == migration.SeedResult.Tables.Count)
        {
            return migration;
        }

        return new DatabaseMigrationResult
        {
            DatabaseCreated = migration.DatabaseCreated,
            IsUpToDate = migration.IsUpToDate,
            AppliedMigrations = migration.AppliedMigrations,
            TotalAppliedInDatabase = migration.TotalAppliedInDatabase,
            SeedResult = new DatabaseSeedResult { Tables = tables.AsReadOnly() },
        };
    }
}
