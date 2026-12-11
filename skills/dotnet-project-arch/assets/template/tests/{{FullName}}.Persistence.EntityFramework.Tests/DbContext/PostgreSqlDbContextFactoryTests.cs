// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework.Tests;

/// <summary>
/// 验证 PostgreSQL 上下文工厂的创建行为。
/// </summary>
[TestClass]
public sealed class PostgreSqlDbContextFactoryTests
{
    /// <summary>
    /// 验证每次创建独立上下文，并绑定对应工厂的连接和身份。
    /// </summary>
    [TestMethod]
    public void Build_WhenCalledAcrossFactories_CreatesIndependentContextsWithTheirOwnIdentity()
    {
        // Arrange
        const string connectionString = "Host=localhost;Database=appdb;Username=test";
// {{#IF_TENANT}}
        string firstTenantId = Guid.NewBusinessId();
        string secondTenantId = Guid.NewBusinessId();
        PostgreSqlDbContextFactory firstFactory = new(connectionString, "app_schema", "first-user", firstTenantId);
        PostgreSqlDbContextFactory secondFactory = new(connectionString, "app_schema", "second-user", secondTenantId);
// {{#ELSE_TENANT}}
        PostgreSqlDbContextFactory firstFactory = new(connectionString, "app_schema", "first-user");
        PostgreSqlDbContextFactory secondFactory = new(connectionString, "app_schema", "second-user");
// {{#ENDIF_TENANT}}

        // Act
        using {{Product}}DbContext firstContext = firstFactory.Build();
        using {{Product}}DbContext secondContext = secondFactory.Build();
        using {{Product}}DbContext anotherFirstContext = firstFactory.Build();

        // Assert
        Assert.IsInstanceOfType<PostgreSqlDbContext>(firstContext);
        Assert.AreNotSame(firstContext, anotherFirstContext);
        NpgsqlConnectionStringBuilder connection = new(firstContext.Database.GetConnectionString());
        Assert.AreEqual("localhost", connection.Host);
        Assert.AreEqual("appdb", connection.Database);
        Assert.AreEqual("test", connection.Username);
        Assert.AreEqual("\"app_schema\"", connection.SearchPath);
// {{#IF_TENANT}}
        Assert.AreEqual(firstTenantId, firstContext.TenantId);
        Assert.AreEqual(secondTenantId, secondContext.TenantId);
        Assert.AreEqual(firstTenantId, anotherFirstContext.TenantId);
// {{#ENDIF_TENANT}}
        Assert.AreEqual("first-user", firstContext.UserId);
        Assert.AreEqual("second-user", secondContext.UserId);
        Assert.AreEqual("first-user", anotherFirstContext.UserId);
    }

    /// <summary>
    /// 验证两个配置架构的模型、查询和迁移历史均相互隔离。
    /// </summary>
    [TestMethod]
    public void Build_WhenRegisteredWithDifferentSchemas_UsesEachSchema()
    {
        // Arrange
        using ServiceProvider firstProvider = BuildProvider(" first_schema ");
        using ServiceProvider secondProvider = BuildProvider("Second Schema");
        using IServiceScope firstScope = firstProvider.CreateScope();
        using IServiceScope secondScope = secondProvider.CreateScope();

        // Act
        using {{Product}}DbContext firstContext = firstScope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>().Build();
        using {{Product}}DbContext secondContext = secondScope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>().Build();

        // Assert
        Assert.AreEqual("first_schema", firstContext.Model.GetDefaultSchema());
        Assert.AreEqual("Second Schema", secondContext.Model.GetDefaultSchema());
        StringAssert.Contains(firstContext.GetService<IHistoryRepository>().GetCreateScript(), "first_schema.\"__EFMigrationsHistory\"");
        StringAssert.Contains(secondContext.GetService<IHistoryRepository>().GetCreateScript(), "\"Second Schema\".\"__EFMigrationsHistory\"");
        Assert.AreEqual("\"Second Schema\"", new NpgsqlConnectionStringBuilder(secondContext.Database.GetConnectionString()).SearchPath);
    }

    /// <summary>
    /// 验证迁移使用相同的部署配置，但仍使用不绑定架构的模型。
    /// </summary>
    [TestMethod]
    public void CreateMigrationContext_WhenPersistenceIsConfigured_UsesRuntimeSchemaAndSchemaNeutralModel()
    {
        // Arrange
        using ServiceProvider services = BuildProvider(" Configured Schema ");
        using IServiceScope scope = services.CreateScope();
        using {{Product}}DbContext runtimeContext = scope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>().Build();
        IDatabaseMigrator databaseMigrator = scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>();

        // Act
        Assert.IsInstanceOfType<PostgreSqlDatabaseMigrator>(databaseMigrator);
        using PostgreSqlDesignTimeDbContext migrationContext = ((PostgreSqlDatabaseMigrator)databaseMigrator).CreateMigrationContext();

        // Assert
        Assert.IsNull(migrationContext.Model.GetDefaultSchema());
        Assert.AreEqual(runtimeContext.Database.GetConnectionString(), migrationContext.Database.GetConnectionString());
        StringAssert.Contains(migrationContext.GetService<IHistoryRepository>().GetCreateScript(), "\"Configured Schema\".\"__EFMigrationsHistory\"");
        CoreOptionsExtension migrationOptions = migrationContext.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!;
        CoreOptionsExtension runtimeOptions = runtimeContext.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()!;
        Assert.IsNull(migrationOptions.Seeder);
        Assert.IsNull(migrationOptions.AsyncSeeder);
        Assert.IsNull(runtimeOptions.Seeder);
        Assert.IsNull(runtimeOptions.AsyncSeeder);
    }

    /// <summary>
    /// 验证设计时模型与部署架构无关，且迁移历史脚本使用目标架构。
    /// </summary>
    [TestMethod]
    public void CreateDbContext_WhenGeneratingDdl_UsesTargetSchemaWithoutEmbeddingItInTheModel()
    {
        // Arrange
        const string connectionString = "Host=localhost;Database=appdb;Username=test";
        using ServiceProvider services = BuildProvider("first_schema");
        using IServiceScope scope = services.CreateScope();
        using {{Product}}DbContext context = scope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>().Build();
        PostgreSqlDesignTimeDbContextFactory designTimeFactory = new();
        using PostgreSqlDesignTimeDbContext firstContext = designTimeFactory.CreateDbContext([$"--{PostgreSqlPersistenceOptions.SchemaKey}", "first_schema", "--connection", connectionString]);
        using PostgreSqlDesignTimeDbContext secondContext = designTimeFactory.CreateDbContext([$"--{PostgreSqlPersistenceOptions.SchemaKey}=Second Schema", $"--connection={connectionString}"]);
        IModel firstModel = firstContext.GetService<IDesignTimeModel>().Model;
        IModel secondModel = secondContext.GetService<IDesignTimeModel>().Model;
        IMigrationsModelDiffer differ = firstContext.GetService<IMigrationsModelDiffer>();

        // Assert
        Assert.IsNull(firstModel.GetDefaultSchema());
        Assert.IsNull(secondModel.GetDefaultSchema());
        Assert.IsFalse(differ.HasDifferences(firstModel.GetRelationalModel(), secondModel.GetRelationalModel()));
        StringAssert.Contains(context.GetService<IHistoryRepository>().GetCreateScript(), "first_schema.\"__EFMigrationsHistory\"");
        StringAssert.Contains(firstContext.GetService<IHistoryRepository>().GetCreateScript(), "first_schema.\"__EFMigrationsHistory\"");
        StringAssert.Contains(secondContext.GetService<IHistoryRepository>().GetCreateScript(), "\"Second Schema\".\"__EFMigrationsHistory\"");
        StringAssert.Contains(secondContext.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent), "\"Second Schema\".\"__EFMigrationsHistory\"");
        Assert.AreEqual("\"Second Schema\"", new NpgsqlConnectionStringBuilder(secondContext.Database.GetConnectionString()).SearchPath);
    }

    /// <summary>
    /// 验证迁移 SQL 不覆盖操作显式指定的架构，也不改写原始 SQL。
    /// </summary>
    [TestMethod]
    public void CreateDbContext_WhenMigrationSpecifiesExplicitSchemaOrRawSql_PreservesThem()
    {
        // Arrange
        PostgreSqlDesignTimeDbContextFactory factory = new();
        using PostgreSqlDesignTimeDbContext context = factory.CreateDbContext([$"--{PostgreSqlPersistenceOptions.SchemaKey}=target_schema", "--connection=Host=localhost;Database=appdb;Username=test"]);
        const string rawSql = "SELECT * FROM manual_table;";
        MigrationOperation[] operations =
        [
            new DropTableOperation { Name = "implicit_table" },
            new DropTableOperation { Name = "explicit_table", Schema = "other_schema" },
            new SqlOperation { Sql = rawSql }
        ];

        // Act
        string script = GenerateMigrationSql(context, operations, context.GetService<IDesignTimeModel>().Model);

        // Assert
        StringAssert.Contains(script, "DROP TABLE target_schema.implicit_table;");
        StringAssert.Contains(script, "DROP TABLE other_schema.explicit_table;");
        StringAssert.Contains(script, rawSql);
    }

    /// <summary>
    /// 验证迁移从环境配置取值，命令行可覆盖架构和非空连接。
    /// </summary>
    [TestMethod]
    [DoNotParallelize]
    public void Resolve_WhenCommandLineOverridesEnvironment_UsesConfiguredSchemaAndConnection()
    {
        // Arrange
        const string schemaKey = "{{Product}}__Persistence__PostgreSql__Schema";
        const string connectionKey = "ConnectionStrings__{{Product}}DbConnection";
        const string envConnection = "Host=env-host;Database=appdb;Username=test";
        const string cliConnection = "Host=cli-host;Database=appdb;Username=test";
        string[] environmentKeys = [schemaKey, connectionKey, PostgreSqlPersistenceOptions.SchemaKey, PersistenceConfigurationKeys.ConnectionString];
        string?[] previousValues = environmentKeys.Select(Environment.GetEnvironmentVariable).ToArray();
        try
        {
            Environment.SetEnvironmentVariable(PostgreSqlPersistenceOptions.SchemaKey, null);
            Environment.SetEnvironmentVariable(PersistenceConfigurationKeys.ConnectionString, null);
            Environment.SetEnvironmentVariable(schemaKey, " env_schema ");
            Environment.SetEnvironmentVariable(connectionKey, envConnection);
            using ServiceProvider provider = BuildProvider(new ConfigurationBuilder().AddEnvironmentVariables().Build());
            using IServiceScope scope = provider.CreateScope();
            using {{Product}}DbContext context = scope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>().Build();

            // Act
            (string Connection, string Schema) cli = PostgreSqlDesignTimeOptionsResolver.Resolve([$"--{PostgreSqlPersistenceOptions.SchemaKey}=cli_schema", $"--connection={cliConnection}"]);
            (string Connection, string Schema) environment = PostgreSqlDesignTimeOptionsResolver.Resolve([]);
            (string Connection, string Schema) blankConnection = PostgreSqlDesignTimeOptionsResolver.Resolve(["--connection= "]);

            // Assert
            Assert.AreEqual((cliConnection, "cli_schema"), cli);
            Assert.AreEqual((envConnection, "env_schema"), environment);
            Assert.AreEqual(environment, blankConnection);
            Assert.AreEqual(environment.Schema, context.Model.GetDefaultSchema());
        }
        finally
        {
            for (int index = 0; index < environmentKeys.Length; index++)
            {
                Environment.SetEnvironmentVariable(environmentKeys[index], previousValues[index]);
            }
        }
    }

    /// <summary>
    /// 验证额外参数不会改变迁移从标准配置键读取的架构。
    /// </summary>
    /// <param name="argument">用于验证的命令行参数。</param>
    [TestMethod]
    [DataRow("--appsettings=legacy.json")]
    [DataRow("--schema=legacy_schema")]
    public void Resolve_WhenAdditionalArgumentIsSpecified_UsesStandardSchemaKey(string argument)
    {
        // Arrange
        string[] args = [argument, $"--{PostgreSqlPersistenceOptions.SchemaKey}=configured_schema"];

        // Act
        (string ConnectionString, string Schema) options = PostgreSqlDesignTimeOptionsResolver.Resolve(args);

        // Assert
        Assert.AreEqual("configured_schema", options.Schema);
    }

    /// <summary>
    /// 验证运行时注册拒绝未配置或为空白的架构。
    /// </summary>
    /// <param name="schema">用于验证的配置值。</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow(" ")]
    public void Configure_WhenSchemaIsMissingOrBlank_RejectsRegistration(string? schema)
    {
        // Arrange
        IConfiguration configuration = BuildConfiguration(schema);

        // Act
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => BuildProvider(configuration));

        // Assert
        StringAssert.Contains(exception.Message, PostgreSqlPersistenceOptions.SchemaKey);
    }

    /// <summary>
    /// 验证迁移不为显式空白的架构值选择默认值。
    /// </summary>
    [TestMethod]
    public void Resolve_WhenSchemaIsBlank_RejectsMigration()
    {
        // Arrange
        string[] args = [$"--{PostgreSqlPersistenceOptions.SchemaKey}= "];

        // Act
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => PostgreSqlDesignTimeOptionsResolver.Resolve(args));

        // Assert
        StringAssert.Contains(exception.Message, PostgreSqlPersistenceOptions.SchemaKey);
    }

    private static string GenerateMigrationSql(PostgreSqlDesignTimeDbContext context, IReadOnlyList<MigrationOperation> operations, IModel model) =>
        string.Concat(context.GetService<IMigrationsSqlGenerator>().Generate(operations, model).Select(command => command.CommandText));

    private static IConfiguration BuildConfiguration(string? schema) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [PersistenceConfigurationKeys.ConnectionString] = "Host=localhost;Database=appdb;Username=test",
            [PostgreSqlPersistenceOptions.SchemaKey] = schema
        }).Build();

    private static ServiceProvider BuildProvider(string schema) => BuildProvider(BuildConfiguration(schema));

    private static ServiceProvider BuildProvider(IConfiguration configuration)
    {
        ServiceCollection services = new();
        services.AddPostgreSqlPersistence(configuration);
        return services.BuildServiceProvider(validateScopes: true);
    }
}
