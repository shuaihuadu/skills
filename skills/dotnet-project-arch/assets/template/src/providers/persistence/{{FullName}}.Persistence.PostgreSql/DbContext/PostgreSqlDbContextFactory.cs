// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

// {{#IF_TENANT}}
/// <inheritdoc />
/// <param name="connectionString">PostgreSQL 连接字符串。</param>
/// <param name="schema">显式指定的 PostgreSQL 架构。</param>
/// <param name="userId">可信调用上下文中的用户标识；无用户时可为 <see langword="null"/>。</param>
/// <param name="tenantId">可信调用上下文中的租户标识；为 <see langword="null"/> 时不按租户过滤。</param>
public sealed class PostgreSqlDbContextFactory(
    string connectionString,
    string schema,
    string? userId = null,
    string? tenantId = null) : I{{Product}}DbContextFactory
{
    private readonly DbContextOptions<PostgreSqlDbContext> _options = PostgreSqlPersistenceOptions.Configure(
        new DbContextOptionsBuilder<PostgreSqlDbContext>(), connectionString, schema).Options;

    /// <inheritdoc />
    public {{Product}}DbContext Build() => new PostgreSqlDbContext(this._options)
    {
        UserId = userId,
        TenantId = tenantId
    };
}
// {{#ELSE_TENANT}}
/// <inheritdoc />
/// <param name="connectionString">PostgreSQL 连接字符串。</param>
/// <param name="schema">显式指定的 PostgreSQL 架构。</param>
/// <param name="userId">可信调用上下文中的用户标识；无用户时可为 <see langword="null"/>。</param>
public sealed class PostgreSqlDbContextFactory(
    string connectionString,
    string schema,
    string? userId = null) : I{{Product}}DbContextFactory
{
    private readonly DbContextOptions<PostgreSqlDbContext> _options = PostgreSqlPersistenceOptions.Configure(
        new DbContextOptionsBuilder<PostgreSqlDbContext>(), connectionString, schema).Options;

    /// <inheritdoc />
    public {{Product}}DbContext Build() => new PostgreSqlDbContext(this._options)
    {
        UserId = userId
    };
}
// {{#ENDIF_TENANT}}
