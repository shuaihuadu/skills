// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

internal static class PostgreSqlDesignTimeOptionsResolver
{
    private const string DefaultConnectionString = "Host=localhost;Database={{ProductSnake}};Username=postgres";

    internal static IConfigurationRoot BuildConfiguration(string[] args) => new ConfigurationBuilder()
        .AddEnvironmentVariables()
        .AddCommandLine(args, new Dictionary<string, string> { ["--connection"] = PersistenceConfigurationKeys.ConnectionString })
        .Build();

    internal static (string ConnectionString, string Schema) Resolve(string[] args) => Resolve(BuildConfiguration(args));

    internal static (string ConnectionString, string Schema) Resolve(IConfigurationRoot configuration)
    {
        string schema = PostgreSqlPersistenceOptions.ResolveSchema(configuration[PostgreSqlPersistenceOptions.SchemaKey]);
        string connectionString = configuration.Providers.Reverse()
            .Select(provider => provider.TryGet(PersistenceConfigurationKeys.ConnectionString, out string? value) ? value : null)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? DefaultConnectionString;
        return (connectionString, schema);
    }
}
