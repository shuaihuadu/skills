// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

#pragma warning disable EF1001
/// <inheritdoc />
internal sealed class PostgreSqlSchemaMigrationsSqlGenerator(
    MigrationsSqlGeneratorDependencies dependencies,
    INpgsqlSingletonOptions npgsqlSingletonOptions,
    IQuerySqlGeneratorFactory querySqlGeneratorFactory)
    : NpgsqlMigrationsSqlGenerator(WithTargetSchema(dependencies), npgsqlSingletonOptions, querySqlGeneratorFactory)
{
    private static MigrationsSqlGeneratorDependencies WithTargetSchema(MigrationsSqlGeneratorDependencies dependencies) =>
        dependencies with
        {
            SqlGenerationHelper = new PostgreSqlDesignTimeSqlGenerationHelper(
                dependencies.SqlGenerationHelper,
                ((PostgreSqlDesignTimeDbContext)dependencies.CurrentContext.Context).Schema)
        };
}
#pragma warning restore EF1001
