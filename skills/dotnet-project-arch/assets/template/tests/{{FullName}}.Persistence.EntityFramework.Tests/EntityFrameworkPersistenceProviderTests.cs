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

    /// <summary>
    /// 验证环境事务跨异步调用传递，回调成功后提交。
    /// </summary>
    [TestMethod]
    public async Task ExecuteInTransactionAsync_WhenCallbackSucceeds_CommitsAmbientTransaction()
    {
        // Arrange
        CancellationToken cancellationToken = this.TestContext.CancellationToken;
        EntityFrameworkPersistenceProvider provider = new();
        TransactionStatus? status = null;

        // Act
        bool result = await provider.ExecuteInTransactionAsync(async () =>
        {
            await Task.Yield();
            Transaction? transaction = Transaction.Current;
            Assert.IsNotNull(transaction);
            Assert.AreEqual(System.Transactions.IsolationLevel.ReadCommitted, transaction.IsolationLevel);
            transaction.TransactionCompleted += (_, args) => status = args.Transaction?.TransactionInformation.Status;
            return true;
        }, cancellationToken);

        // Assert
        Assert.IsTrue(result);
        Assert.AreEqual(TransactionStatus.Committed, status);
    }

    /// <summary>
    /// 验证嵌套调用加入外层环境事务，内层成功后外层仍可回滚。
    /// </summary>
    [TestMethod]
    public async Task ExecuteInTransactionAsync_WhenOuterCallbackFails_AbortsJoinedTransaction()
    {
        // Arrange
        CancellationToken cancellationToken = this.TestContext.CancellationToken;
        EntityFrameworkPersistenceProvider provider = new();
        TransactionStatus? status = null;
        InvalidOperationException failure = new("Outer callback failed.");

        // Act
        InvalidOperationException actual = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => provider.ExecuteInTransactionAsync<bool>(async () =>
        {
            Transaction? outer = Transaction.Current;
            Assert.IsNotNull(outer);
            string transactionId = outer.TransactionInformation.LocalIdentifier;
            outer.TransactionCompleted += (_, args) => status = args.Transaction?.TransactionInformation.Status;
            await provider.ExecuteInTransactionAsync(() =>
            {
                Assert.AreEqual(transactionId, Transaction.Current?.TransactionInformation.LocalIdentifier);
                return Task.FromResult(true);
            }, cancellationToken);
            throw failure;
        }, cancellationToken));

        // Assert
        Assert.AreSame(failure, actual);
        Assert.AreEqual(TransactionStatus.Aborted, status);
    }

    /// <summary>
    /// 验证可串行化事务提交，并允许普通事务入口加入但不降低隔离级别。
    /// </summary>
    [TestMethod]
    public async Task ExecuteInSerializableTransactionAsync_WithNestedOperation_PreservesIsolationAndCommits()
    {
        // Arrange
        EntityFrameworkPersistenceProvider provider = new();
        TransactionStatus? status = null;
        CancellationToken cancellationToken = this.TestContext.CancellationToken;

        // Act
        bool result = await provider.ExecuteInSerializableTransactionAsync(async () =>
        {
            Transaction transaction = Transaction.Current!;
            Assert.AreEqual(System.Transactions.IsolationLevel.Serializable, transaction.IsolationLevel);
            transaction.TransactionCompleted += (_, args) => status = args.Transaction?.TransactionInformation.Status;
            return await provider.ExecuteInTransactionAsync(() =>
            {
                Assert.AreSame(transaction, Transaction.Current);
                return Task.FromResult(true);
            }, cancellationToken);
        }, cancellationToken);

        // Assert
        Assert.IsTrue(result);
        Assert.AreEqual(TransactionStatus.Committed, status);
    }

    /// <summary>
    /// 验证不能把低隔离级别外层事务伪装为可串行化事务。
    /// </summary>
    [TestMethod]
    public async Task ExecuteInSerializableTransactionAsync_WithReadCommittedOuterTransaction_RejectsBeforeOperation()
    {
        // Arrange
        EntityFrameworkPersistenceProvider provider = new();
        bool called = false;
        CancellationToken cancellationToken = this.TestContext.CancellationToken;

        // Act
        await provider.ExecuteInTransactionAsync(async () =>
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => provider.ExecuteInSerializableTransactionAsync(() =>
            {
                called = true;
                return Task.FromResult(true);
            }, cancellationToken));
            return true;
        }, cancellationToken);

        // Assert
        Assert.IsFalse(called);
    }

    /// <summary>
    /// 验证回调结束前取消时，即使回调正常返回也不提交事务。
    /// </summary>
    /// <returns>表示异步测试的任务</returns>
    [TestMethod]
    public async Task ExecuteInTransactionAsync_WhenCancelledBeforeCompletion_AbortsTransaction()
    {
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(this.TestContext.CancellationToken);
        EntityFrameworkPersistenceProvider provider = new();
        TransactionStatus? status = null;

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => provider.ExecuteInTransactionAsync(() =>
        {
            Transaction? transaction = Transaction.Current;
            Assert.IsNotNull(transaction);
            transaction.TransactionCompleted += (_, args) => status = args.Transaction?.TransactionInformation.Status;
            cancellation.Cancel();
            return Task.FromResult(true);
        }, cancellation.Token));

        Assert.AreEqual(TransactionStatus.Aborted, status);
    }
}
