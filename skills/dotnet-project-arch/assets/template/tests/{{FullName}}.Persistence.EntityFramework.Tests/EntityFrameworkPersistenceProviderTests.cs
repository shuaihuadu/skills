// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework.Tests;

/// <summary>
/// 验证共享持久化模型的表映射、关系约束和事务行为。
/// </summary>
[TestClass]
public sealed class EntityFrameworkPersistenceProviderTests
{
    /// <summary>
    /// 获取或设置 MSTest 提供的测试上下文，用于传递当前测试的取消令牌。
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// 验证默认或显式配置的 PostgreSQL 提供程序和仓储按次创建，工厂按作用域复用。
    /// </summary>
    /// <param name="providerType">显式配置的提供程序，或 null 表示省略配置。</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow("PostgreSql")]
    public void UsePersistence_WhenProviderIsDefaultOrPostgreSql_RegistersTransientServicesWithScopedFactory(string? providerType)
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            ["{{Product}}:Providers:CacheProvider"] = "Default",
            ["ConnectionStrings:{{Product}}DbConnection"] = "Host=localhost;Database=appdb;Username=test",
            [PostgreSqlPersistenceOptions.SchemaKey] = "app_schema",
        };
        if (providerType is not null)
        {
            settings["{{Product}}:Providers:PersistenceProvider"] = providerType;
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);

        // Act
        {{Product}}Builder result = builder.UsePersistence();
        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope firstScope = serviceProvider.CreateScope();
        using IServiceScope secondScope = serviceProvider.CreateScope();
        IPersistenceProvider provider = firstScope.ServiceProvider.GetRequiredService<IPersistenceProvider>();
        I{{Product}}DbContextFactory factory = firstScope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>();
        using {{Product}}DbContext firstContext = factory.Build();
        using {{Product}}DbContext secondContext = factory.Build();

        // Assert
        Assert.AreSame(builder, result);
        Assert.IsInstanceOfType<EntityFrameworkPersistenceProvider>(provider);
        Assert.AreNotSame(provider, firstScope.ServiceProvider.GetRequiredService<IPersistenceProvider>());
        Assert.AreSame(factory, firstScope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>());
        Assert.AreNotSame(factory, secondScope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>());
        Assert.IsNull(firstScope.ServiceProvider.GetService<{{Product}}DbContext>());
        Assert.AreNotSame(firstContext, secondContext);
        Assert.IsInstanceOfType<PostgreSqlDbContext>(firstContext);
        Assert.AreEqual("app_schema", firstContext.Model.GetDefaultSchema());
        Assert.AreEqual(ConnectionState.Closed, firstContext.Database.GetDbConnection().State);
    }

    /// <summary>
    /// 验证带键的提供程序和上下文工厂在同一作用域内复用同键工厂。
    /// </summary>
    [TestMethod]
    public void AddEntityFrameworkPersistence_WhenServiceIdIsSpecified_UsesSameScopedFactory()
    {
        // Arrange
        const string serviceId = "named";
        int factoryBuildCount = 0;
        ServiceCollection services = new();
        services.AddEntityFrameworkPersistence(_ =>
        {
            factoryBuildCount++;
            return new PostgreSqlDbContextFactory("Host=localhost;Database=appdb;Username=test", "app_schema");
        }, serviceId);
        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = serviceProvider.CreateScope();

        // Act
        IPersistenceProvider provider = scope.ServiceProvider.GetRequiredKeyedService<IPersistenceProvider>(serviceId);
        I{{Product}}DbContextFactory factory1 = scope.ServiceProvider.GetRequiredKeyedService<I{{Product}}DbContextFactory>(serviceId);
        I{{Product}}DbContextFactory factory2 = scope.ServiceProvider.GetRequiredKeyedService<I{{Product}}DbContextFactory>(serviceId);

        // Assert
        Assert.IsInstanceOfType<EntityFrameworkPersistenceProvider>(provider);
        Assert.AreSame(factory1, factory2);
        Assert.AreEqual(1, factoryBuildCount);
    }

    /// <summary>
    /// 验证直接指定连接和架构可注册 PostgreSQL 持久化服务，无需数据库连接。
    /// </summary>
    [TestMethod]
    public void AddPostgreSqlPersistence_WhenConnectionStringIsSupplied_RegistersPostgreSqlServices()
    {
        // Arrange
        const string connectionString = "Host=localhost;Database=appdb;Username=test";
        ServiceCollection services = new();

        // Act
        IServiceCollection result = services.AddPostgreSqlPersistence(connectionString, "app_schema");
        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = serviceProvider.CreateScope();
        I{{Product}}DbContextFactory factory = scope.ServiceProvider.GetRequiredService<I{{Product}}DbContextFactory>();
        using {{Product}}DbContext context = factory.Build();

        // Assert
        Assert.AreSame(services, result);
        Assert.IsInstanceOfType<EntityFrameworkPersistenceProvider>(scope.ServiceProvider.GetRequiredService<IPersistenceProvider>());
        Assert.IsInstanceOfType<PostgreSqlDbContext>(context);
        NpgsqlConnectionStringBuilder connection = new(context.Database.GetConnectionString());
        Assert.AreEqual("localhost", connection.Host);
        Assert.AreEqual("appdb", connection.Database);
        Assert.AreEqual("test", connection.Username);
        Assert.AreEqual("\"app_schema\"", connection.SearchPath);
        Assert.AreEqual(ConnectionState.Closed, context.Database.GetDbConnection().State);
    }

    /// <summary>
    /// 验证直接指定无效连接字符串时拒绝注册，且异常不回显凭据。
    /// </summary>
    /// <param name="connectionString">用于验证的连接字符串。</param>
    [TestMethod]
    [DataRow(" ")]
    [DataRow("Password=sample-secret;Port=invalid")]
    [DataRow("Password=sample-secret;Database=appdb")]
    public void AddPostgreSqlPersistence_WhenConnectionStringIsInvalid_RejectsRegistration(string connectionString)
    {
        ServiceCollection services = new();

        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => services.AddPostgreSqlPersistence(connectionString, "app_schema"));

        Assert.IsFalse(exception.ToString().Contains("sample-secret", StringComparison.Ordinal));
        Assert.HasCount(0, services);
    }

    /// <summary>
    /// 验证无效 PostgreSQL 连接配置在注册时被拒绝，且错误不回显连接字符串。
    /// </summary>
    /// <param name="connectionString">用于验证的连接字符串。</param>
    [TestMethod]
    [DataRow(null)]
    [DataRow(" ")]
    [DataRow("Password=sample-secret;Port=invalid")]
    [DataRow("Password=sample-secret;Database=appdb")]
    public void UsePersistence_WhenConnectionIsInvalid_RejectsRegistration(string? connectionString)
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["{{Product}}:Providers:PersistenceProvider"] = "PostgreSql",
            ["ConnectionStrings:{{Product}}DbConnection"] = connectionString,
        }).Build();
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);
        ServiceDescriptor[] initialServices = [.. services];

        // Act
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => builder.UsePersistence());

        // Assert
        StringAssert.Contains(exception.Message, "ConnectionStrings:{{Product}}DbConnection");
        Assert.IsFalse(exception.ToString().Contains("sample-secret", StringComparison.Ordinal));
        CollectionAssert.AreEqual(initialServices, services.ToArray());
    }

    /// <summary>
    /// 验证未实现或未知的提供程序不会静默注册为 PostgreSQL。
    /// </summary>
    /// <param name="providerType">不受支持的提供程序配置值。</param>
    [TestMethod]
    [DataRow("SqlServer")]
    [DataRow("99")]
    public void UsePersistence_WhenProviderIsUnsupported_RejectsRegistration(string providerType)
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["{{Product}}:Providers:PersistenceProvider"] = providerType,
        }).Build();
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);
        ServiceDescriptor[] initialServices = [.. services];

        // Act
        void RegisterPersistence() => builder.UsePersistence();

        // Assert
        Assert.ThrowsExactly<NotSupportedException>(RegisterPersistence);
        CollectionAssert.AreEqual(initialServices, services.ToArray());
    }
}
