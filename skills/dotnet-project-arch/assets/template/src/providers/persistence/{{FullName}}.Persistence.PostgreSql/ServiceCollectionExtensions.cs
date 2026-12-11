// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

/// <summary>
/// PostgreSQL 持久化服务的注册扩展。
/// </summary>
internal static class ServiceCollectionExtensions
{
    /// <summary>
    /// 根据应用配置注册 PostgreSQL 持久化服务及其上下文工厂。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configuration">包含 PostgreSQL 连接字符串和架构的应用配置。</param>
    /// <returns>传入的服务集合，便于链式配置。</returns>
    /// <exception cref="InvalidOperationException">连接字符串或架构配置缺失或无效。</exception>
    internal static IServiceCollection AddPostgreSqlPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        string connectionString = ValidateConnectionString(
            configuration[PersistenceConfigurationKeys.ConnectionString],
            PersistenceConfigurationKeys.ConnectionString);
        string schema = PostgreSqlPersistenceOptions.ResolveSchema(configuration[PostgreSqlPersistenceOptions.SchemaKey]);
        return RegisterPersistence(services, connectionString, schema);
    }

    /// <summary>
    /// 使用指定连接字符串和架构注册 PostgreSQL 持久化服务及其上下文工厂。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="connectionString">PostgreSQL 连接字符串。</param>
    /// <param name="schema">显式指定的 PostgreSQL 架构。</param>
    /// <returns>传入的服务集合，便于链式配置。</returns>
    /// <exception cref="InvalidOperationException">连接字符串或架构缺失或无效。</exception>
    internal static IServiceCollection AddPostgreSqlPersistence(this IServiceCollection services, string connectionString, string schema)
    {
        ArgumentNullException.ThrowIfNull(services);

        return RegisterPersistence(services, ValidateConnectionString(connectionString, "PostgreSQL connection string"), PostgreSqlPersistenceOptions.ResolveSchema(schema));
    }

    private static string ValidateConnectionString(string? connectionString, string connectionStringSource)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"{connectionStringSource} is required.");
        }

        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = [with(connectionString)];
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException($"{connectionStringSource} is not a valid PostgreSQL connection string.");
        }

        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            throw new InvalidOperationException($"{connectionStringSource} must specify a PostgreSQL host.");
        }

        return connectionString;
    }

    private static IServiceCollection RegisterPersistence(IServiceCollection services, string connectionString, string schema)
    {
        services.AddSingleton<IDatabaseMigrator>(provider => new PostgreSqlDatabaseMigrator(connectionString, schema,
            provider.GetService<ILogger<PostgreSqlDatabaseMigrator>>()));
        return services.AddEntityFrameworkPersistence(_ => new PostgreSqlDbContextFactory(connectionString, schema));
    }
}
