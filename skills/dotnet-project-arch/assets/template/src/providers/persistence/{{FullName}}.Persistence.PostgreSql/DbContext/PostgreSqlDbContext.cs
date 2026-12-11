// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

/// <summary>
/// 表示 PostgreSQL 持久化上下文。
/// </summary>
/// <param name="options">包含 PostgreSQL 连接设置的上下文选项。</param>
public class PostgreSqlDbContext(DbContextOptions options) : {{Product}}DbContext(options)
{
    internal string Schema { get; } = PostgreSqlPersistenceOptions.ResolveSchema(RelationalOptionsExtension.Extract(options).MigrationsHistoryTableSchema);

    /// <summary>
    /// 获取是否在 EF 模型中指定目标架构。
    /// </summary>
    protected virtual bool ApplyDefaultSchemaToModel => true;

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.UseSnakeCaseNamingConvention();
        optionsBuilder.ReplaceService<IModelCacheKeyFactory, PostgreSqlModelCacheKeyFactory>();
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        if (this.ApplyDefaultSchemaToModel)
        {
            modelBuilder.HasDefaultSchema(this.Schema);
        }

        // 在此处配置 PostgreSQL 专属约束、jsonb 列和过滤索引。
// {{#IF_SAMPLE}}
        modelBuilder.Entity<SampleEntity>().ToTable(table =>
            table.HasCheckConstraint("ck_samples_status", "status IN ('Active', 'Disabled')"));
// {{#ENDIF_SAMPLE}}
    }
}
