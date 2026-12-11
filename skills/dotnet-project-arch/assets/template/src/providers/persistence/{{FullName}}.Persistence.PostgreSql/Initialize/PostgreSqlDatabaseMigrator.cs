// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

/// <inheritdoc />
internal sealed class PostgreSqlDatabaseMigrator(string connectionString, string schema, ILogger<PostgreSqlDatabaseMigrator>? logger = null) : IDatabaseMigrator
{
    /// <inheritdoc />
    public async Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
    {
        await using PostgreSqlDesignTimeDbContext context = this.CreateMigrationContext();

        string[] migrations = [.. context.Database.GetMigrations()];

        if (migrations.Length == 0)
        {
            throw new InvalidOperationException("The selected persistence provider has no database migrations.");
        }

        IRelationalDatabaseCreator databaseCreator = context.GetService<IRelationalDatabaseCreator>();
        bool databaseExists = await databaseCreator.ExistsAsync(cancellationToken).ConfigureAwait(false);
        HashSet<string> appliedBefore = databaseExists
            ? [.. await context.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)]
            : [];

        int pendingCount = migrations.Count(migration => !appliedBefore.Contains(migration));

        logger?.LogInformation("正在初始化 PostgreSQL 架构 {Schema}，待应用迁移 {PendingCount} 项。", schema, pendingCount);

        await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);

        List<string> appliedAfter = [.. await context.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)];

        return new DatabaseMigrationResult
        {
            DatabaseCreated = !databaseExists,
            IsUpToDate = pendingCount == 0,
            AppliedMigrations = appliedAfter.Where(migration => !appliedBefore.Contains(migration)).ToList().AsReadOnly(),
            TotalAppliedInDatabase = appliedAfter.Count
        };
    }

    /// <summary>
    /// 使用部署配置创建 PostgreSQL 迁移上下文。
    /// </summary>
    /// <returns>由调用方负责释放的迁移上下文。</returns>
    internal PostgreSqlDesignTimeDbContext CreateMigrationContext() => new(connectionString, schema);
}
