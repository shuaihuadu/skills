namespace {{FullName}}.Persistence.EntityFramework.Tests;

/// <summary>
/// 验证迁移执行器对模块种子数据贡献者的调度。
/// </summary>
[TestClass]
public sealed class DatabaseMigrationExecutorTests
{
    /// <summary>
    /// 获取或设置测试上下文。
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// 验证迁移后按注册顺序执行所有贡献者，并保留 Provider 的结果。
    /// </summary>
    [TestMethod]
    public async Task MigrateAsync_WhenMultipleContributorsAreRegistered_RunsThemInOrderAndCombinesResults()
    {
        // Arrange
        List<string> calls = [];
        DatabaseMigrationResult providerResult = new()
        {
            IsUpToDate = true,
            TotalAppliedInDatabase = 1,
            SeedResult = new DatabaseSeedResult { Tables = [new DataTableSeedResult { TableName = "permissions" }] },
        };
        ServiceCollection services = new();
        services.AddLogging();
        services.AddScoped<IDatabaseMigrator>(_ => new StubMigrator(calls, providerResult));
        services.AddDbMigrationExecutor();
        services.AddScoped<IDatabaseSeedDataContributor>(_ => new StubContributor(calls, "first"));
        services.AddScoped<IDatabaseSeedDataContributor>(_ => new StubContributor(calls, "second"));
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        DatabaseMigrationExecutor executor = scope.ServiceProvider.GetRequiredService<DatabaseMigrationExecutor>();

        // Act
        DatabaseMigrationResult result = await executor.MigrateAsync(this.TestContext.CancellationToken);

        // Assert
        CollectionAssert.AreEqual(new[] { "migrate", "first", "second" }, calls);
        CollectionAssert.AreEqual(new[] { "permissions", "first", "second" }, result.SeedResult.Tables.Select(table => table.TableName).ToArray());
        Assert.IsTrue(result.IsUpToDate);
        Assert.AreEqual(1, result.TotalAppliedInDatabase);
    }

    /// <inheritdoc />
    private sealed class StubMigrator(List<string> calls, DatabaseMigrationResult result) : IDatabaseMigrator
    {
        /// <inheritdoc />
        public Task<DatabaseMigrationResult> MigrateAsync(CancellationToken cancellationToken = default)
        {
            calls.Add("migrate");
            return Task.FromResult(result);
        }
    }

    /// <inheritdoc />
    private sealed class StubContributor(List<string> calls, string tableName) : IDatabaseSeedDataContributor
    {
        /// <inheritdoc />
        public Task<IReadOnlyList<DataTableSeedResult>> SeedAsync(CancellationToken cancellationToken = default)
        {
            calls.Add(tableName);
            return Task.FromResult<IReadOnlyList<DataTableSeedResult>>([new DataTableSeedResult { TableName = tableName }]);
        }
    }
}
