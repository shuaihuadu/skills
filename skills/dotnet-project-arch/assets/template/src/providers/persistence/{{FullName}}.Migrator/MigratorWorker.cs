// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Migrator;

internal sealed class MigratorWorker(
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime applicationLifetime,
    MigratorExitCode exitCode,
    ILogger<MigratorWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        string stage = "解析初始化服务";
        try
        {
            await using (AsyncServiceScope scope = scopeFactory.CreateAsyncScope())
            {
                DatabaseMigrationExecutor initializer = scope.ServiceProvider.GetRequiredService<DatabaseMigrationExecutor>();

                stage = "数据库迁移和种子数据初始化";
                logger.LogInformation("开始执行数据库迁移和种子数据初始化。");
                DatabaseMigrationResult migration = await initializer.MigrateAsync(cancellationToken).ConfigureAwait(false);
                this.LogMigrationResult(migration);
                this.LogSeedResult(migration.SeedResult);

                stage = "释放初始化资源";
            }

            stage = "完成初始化";
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogInformation("数据库迁移和种子数据初始化已完成。");
            exitCode.MarkSucceeded();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("数据库初始化已取消：阶段 {Stage}。", stage);
        }
        catch (Exception exception)
        {
            logger.LogCritical(
                "数据库初始化失败：阶段 {Stage}，异常类型 {ErrorType}，SQLSTATE {SqlState}。",
                stage,
                exception.GetType().Name,
                (exception.GetBaseException() as DbException)?.SqlState);
        }
        finally
        {
            applicationLifetime.StopApplication();
        }
    }

    private void LogMigrationResult(DatabaseMigrationResult result)
    {
        logger.LogInformation(
            "数据库迁移完成：新建数据库 {DatabaseCreated}，执行前已是最新 {IsUpToDate}，本次应用 {AppliedCount} 项，累计 {TotalApplied} 项。",
            result.DatabaseCreated,
            result.IsUpToDate,
            result.AppliedMigrations.Count,
            result.TotalAppliedInDatabase);

        foreach (string migration in result.AppliedMigrations)
        {
            logger.LogInformation("已应用数据库迁移：{MigrationName}。", migration);
        }
    }

    private void LogSeedResult(DatabaseSeedResult result)
    {
        foreach (DataTableSeedResult table in result.Tables)
        {
            logger.LogInformation("种子表 {TableName}：写入 {RecordCount} 条，跳过 {Skipped}。", table.TableName, table.RecordCount, table.Skipped);
        }

        logger.LogInformation(
            "种子数据汇总：处理 {TableCount} 张表，写入 {RecordCount} 条，跳过 {SkippedTableCount} 张表。",
            result.Tables.Count,
            result.Tables.Sum(table => table.RecordCount),
            result.Tables.Count(table => table.Skipped));
    }
}
