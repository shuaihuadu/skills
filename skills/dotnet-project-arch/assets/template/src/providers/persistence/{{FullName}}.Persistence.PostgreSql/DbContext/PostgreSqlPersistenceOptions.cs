// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

internal static class PostgreSqlPersistenceOptions
{
    internal const string SchemaKey = $"{{Product}}:Persistence:{nameof(PersistenceProviderType.PostgreSql)}:Schema";

    /// <summary>
    /// 校验必填的 PostgreSQL schema，不使用代码默认值。
    /// </summary>
    /// <param name="schema">待校验的 schema；null 表示未配置。</param>
    /// <returns>去除首尾空白后的 schema 名称。</returns>
    /// <exception cref="InvalidOperationException">schema 未配置或仅包含空白。</exception>
    internal static string ResolveSchema(string? schema) =>
        string.IsNullOrWhiteSpace(schema)
            ? throw new InvalidOperationException($"'{SchemaKey}' must specify a non-blank PostgreSQL schema.")
            : schema.Trim();

    /// <summary>
    /// 配置 PostgreSQL 连接，使未限定 schema 的访问和 EF 迁移历史表指向同一目标。
    /// </summary>
    /// <typeparam name="TContext">要配置的数据库上下文类型。</typeparam>
    /// <param name="builder">要配置的 EF Core 选项构建器。</param>
    /// <param name="connectionString">原始 PostgreSQL 连接字符串。</param>
    /// <param name="schema">显式指定的目标 schema。</param>
    /// <returns>已配置 PostgreSQL Provider 的原构建器。</returns>
    /// <exception cref="InvalidOperationException">schema 为空或仅包含空白。</exception>
    internal static DbContextOptionsBuilder<TContext> Configure<TContext>(
        DbContextOptionsBuilder<TContext> builder,
        string connectionString,
        string schema) where TContext : DbContext
    {
        schema = ResolveSchema(schema);
        NpgsqlConnectionStringBuilder settings = [with(connectionString)];
        // 按单个 PostgreSQL 标识符引用 schema，保留大小写，并避免逗号被解释为多个搜索路径项。
        settings.SearchPath = $"\"{schema.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        return builder.UseNpgsql(settings.ConnectionString, options => options.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema));
    }
}
