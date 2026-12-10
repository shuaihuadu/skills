// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

/// <summary>
/// 为 EF Core 提供不绑定目标架构的迁移模型，以及面向目标架构生成的迁移 SQL。
/// </summary>
/// <param name="connectionString">PostgreSQL 连接字符串。</param>
/// <param name="schema">目标架构名称。</param>
public sealed class PostgreSqlDesignTimeDbContext(string connectionString, string schema)
    : PostgreSqlDbContext(PostgreSqlPersistenceOptions.Configure(
        new DbContextOptionsBuilder<PostgreSqlDesignTimeDbContext>(),
        connectionString,
        schema).Options)
{
    /// <inheritdoc />
    protected override bool ApplyDefaultSchemaToModel => false;

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.ReplaceService<IMigrationsSqlGenerator, PostgreSqlSchemaMigrationsSqlGenerator>();
    }
}
