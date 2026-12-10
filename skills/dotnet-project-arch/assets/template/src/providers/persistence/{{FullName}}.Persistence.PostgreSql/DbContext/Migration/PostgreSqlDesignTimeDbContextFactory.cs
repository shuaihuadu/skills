// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

/// <inheritdoc />
public sealed class PostgreSqlDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgreSqlDesignTimeDbContext>
{
    /// <inheritdoc />
    public PostgreSqlDesignTimeDbContext CreateDbContext(string[] args)
    {
        IConfigurationRoot configuration = PostgreSqlDesignTimeOptionsResolver.BuildConfiguration(args);
        (string connectionString, string schema) = PostgreSqlDesignTimeOptionsResolver.Resolve(configuration);
        return new PostgreSqlDesignTimeDbContext(connectionString, schema);
    }
}
