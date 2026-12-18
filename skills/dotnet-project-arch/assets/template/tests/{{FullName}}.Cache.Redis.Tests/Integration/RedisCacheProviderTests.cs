[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace {{FullName}}.Cache.Redis.Tests.Integration;

/// <summary>
/// 使用独立 Redis 容器验证缓存行为与宿主注册。
/// </summary>
[TestClass]
[TestCategory("Integration")]
public sealed class RedisCacheProviderTests
{
    private static readonly RedisContainer _redis = new RedisBuilder("redis:7.4-alpine").Build();

    /// <summary>
    /// 启动缓存测试专用的 Redis 容器。
    /// </summary>
    /// <param name="context">测试上下文。</param>
    /// <returns>表示容器启动的任务。</returns>
    [ClassInitialize]
    public static Task StartRedisAsync(TestContext context) => _redis.StartAsync(context.CancellationToken);

    /// <summary>
    /// 释放缓存测试专用的 Redis 容器。
    /// </summary>
    /// <returns>表示容器释放的任务。</returns>
    [ClassCleanup]
    public static Task StopRedisAsync() => _redis.DisposeAsync().AsTask();

    /// <summary>
    /// 验证独立连接共享同一数据库的缓存，读、覆盖和重复删除保持一致。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task CacheOperations_WhenUsingIndependentConnections_ShareRedisValuesAsync()
    {
        // Arrange
        using ServiceProvider writerServices = BuildServices(database: 1);
        using ServiceProvider readerServices = BuildServices(database: 1, provider: "Redis");
        ICacheProvider writer = writerServices.GetRequiredService<ICacheProvider>();
        ICacheProvider reader = readerServices.GetRequiredService<ICacheProvider>();
        string key = Guid.NewGuid().ToString();
        CancellationToken cancellationToken = TestContext.CancellationToken;
        Dictionary<string, string> payload = new() { ["name"] = "缓存值" };

        // Act
        await writer.SetAsync(key, payload, cancellationToken: cancellationToken);
        Dictionary<string, string>? original = await reader.GetAsync<string, Dictionary<string, string>>(key, cancellationToken);
        await reader.SetAsync(key, 0, cancellationToken: cancellationToken);
        int? zero = await writer.GetAsync<string, int?>(key, cancellationToken);
        await writer.RemoveAsync(key, cancellationToken);
        await writer.RemoveAsync(key, cancellationToken);
        int? missing = await reader.GetAsync<string, int?>(key, cancellationToken);

        // Assert
        Assert.AreNotSame(GetCacheConnection(writerServices), GetCacheConnection(readerServices));
        Assert.AreSame(writer, writerServices.GetRequiredService<ICacheProvider>());
        Assert.IsNotNull(original);
        Assert.AreEqual(payload["name"], original["name"]);
        Assert.AreEqual(0, zero);
        Assert.IsNull(missing);
    }

    /// <summary>
    /// 验证两种写入方式兼容原子取出，重复添加不覆盖，跨实例并发只能取出一次。
    /// </summary>
    /// <param name="useTryAdd">是否使用不覆盖写入。</param>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task GetAndRemoveAsync_WhenConsumedConcurrently_ReturnsOriginalValueOnlyOnceAsync(bool useTryAdd)
    {
        // Arrange
        using ServiceProvider firstServices = BuildServices(database: 9);
        using ServiceProvider secondServices = BuildServices(database: 9);
        ICacheProvider first = firstServices.GetRequiredService<ICacheProvider>();
        ICacheProvider second = secondServices.GetRequiredService<ICacheProvider>();
        string key = Guid.NewBusinessId();
        Dictionary<string, string> payload = new() { ["name"] = "一次性值" };
        CancellationToken cancellationToken = this.TestContext.CancellationToken;
        if (useTryAdd)
        {
            Assert.IsTrue(await first.TryAddAsync(key, payload, TimeSpan.FromMinutes(1), cancellationToken));
        }
        else
        {
            await first.SetAsync(key, payload, TimeSpan.FromMinutes(1), cancellationToken);
        }

        // Act
        bool duplicateAdded = await second.TryAddAsync(key, new Dictionary<string, string> { ["name"] = "replacement" }, TimeSpan.FromMinutes(1), cancellationToken);
        Dictionary<string, string>?[] results = await Task.WhenAll(Enumerable.Range(0, 16).Select(index =>
            (index % 2 == 0 ? first : second).ConsumeAsync<string, Dictionary<string, string>>(key, cancellationToken)));
        Dictionary<string, string>? missing = await first.GetAsync<string, Dictionary<string, string>>(key, cancellationToken);

        // Assert
        Assert.IsFalse(duplicateAdded);
        Assert.AreEqual(1, results.Count(value => value is not null));
        Assert.AreEqual(payload["name"], results.Single(value => value is not null)!["name"]);
        Assert.IsNull(missing);
    }

    /// <summary>
    /// 验证 JSON 表示相同的不同键类型、不同数据库及队列连接不会串用。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task CacheOperations_WhenUsingDifferentKeyTypesOrDatabases_KeepValuesIsolatedAsync()
    {
        // Arrange
        using ServiceProvider firstServices = BuildServices(database: 2, includeQueue: true);
        using ServiceProvider secondServices = BuildServices(database: 3);
        ICacheProvider first = firstServices.GetRequiredService<ICacheProvider>();
        ICacheProvider second = secondServices.GetRequiredService<ICacheProvider>();
        CancellationToken cancellationToken = TestContext.CancellationToken;

        // Act
        await first.SetAsync(42, "integer", cancellationToken: cancellationToken);
        await first.SetAsync(42L, "long", cancellationToken: cancellationToken);
        await second.RemoveAsync(42, cancellationToken);
        string? firstValue = await first.GetAsync<int, string>(42, cancellationToken);
        string? otherType = await first.GetAsync<long, string>(42L, cancellationToken);
        string? otherDatabase = await second.GetAsync<int, string>(42, cancellationToken);

        // Assert
        Assert.AreEqual("integer", firstValue);
        Assert.AreEqual("long", otherType);
        Assert.IsNull(otherDatabase);
        Assert.IsNull(firstServices.GetService<IConnectionMultiplexer>());
        Assert.AreNotSame(GetCacheConnection(firstServices), firstServices.GetRequiredKeyedService<IConnectionMultiplexer>(
            RedisQueueOptions.ConfigurationSectionName));
    }

    /// <summary>
    /// 验证覆盖按显式时长重设过期时间，键到期后读为未命中。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task SetAsync_WhenOverwritingEntry_ResetsAbsoluteExpirationAsync()
    {
        // Arrange
        const int Database = 4;
        using ServiceProvider services = BuildServices(Database);
        ICacheProvider cache = services.GetRequiredService<ICacheProvider>();
        IConnectionMultiplexer connection = GetCacheConnection(services);
        IDatabase database = connection.GetDatabase(Database);
        string key = Guid.NewGuid().ToString();
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        CancellationToken cancellationToken = deadline.Token;
        await cache.SetAsync(key, "original", TimeSpan.FromMinutes(1), cancellationToken);
        RedisKey redisKey = connection.GetServer(connection.GetEndPoints().Single()).Keys(Database, "{{ProductLower}}:cache:*").Single();

        // Act
        await cache.SetAsync(key, "replacement", TimeSpan.FromSeconds(2), cancellationToken);
        TimeSpan? remaining = await database.KeyTimeToLiveAsync(redisKey);
        string? value = await cache.GetAsync<string, string>(key, cancellationToken);
        while (await cache.GetAsync<string, string>(key, cancellationToken) is not null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }

        // Assert
        Assert.IsTrue(remaining is { } ttl && ttl > TimeSpan.Zero && ttl <= TimeSpan.FromSeconds(2));
        Assert.AreEqual("replacement", value);
        Assert.IsFalse(await database.KeyExistsAsync(redisKey));
    }

    /// <summary>
    /// 验证省略过期时长或显式传入 null 时，不设置过期时间，覆盖时清除原有过期时间。
    /// </summary>
    /// <param name="databaseIndex">测试使用的独立数据库编号。</param>
    /// <param name="overwrite">是否覆盖已有过期时间的键。</param>
    /// <param name="passNull">是否显式传入 null。</param>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    [DataRow(6, false, false)]
    [DataRow(7, true, false)]
    [DataRow(8, true, true)]
    public async Task SetAsync_WhenExpirationIsOmittedOrNull_StoresValueWithoutExpirationAsync(int databaseIndex, bool overwrite, bool passNull)
    {
        // Arrange
        using ServiceProvider services = BuildServices(databaseIndex);
        ICacheProvider cache = services.GetRequiredService<ICacheProvider>();
        IConnectionMultiplexer connection = GetCacheConnection(services);
        IDatabase database = connection.GetDatabase(databaseIndex);
        string key = Guid.NewGuid().ToString();
        CancellationToken cancellationToken = TestContext.CancellationToken;
        if (overwrite)
        {
            await cache.SetAsync(key, "original", TimeSpan.FromMinutes(1), cancellationToken);
        }

        // Act
        if (passNull)
        {
            await cache.SetAsync(key, "persistent", expiration: null, cancellationToken: cancellationToken);
        }
        else
        {
            await cache.SetAsync(key, "persistent");
        }

        RedisKey redisKey = connection.GetServer(connection.GetEndPoints().Single()).Keys(databaseIndex, "{{ProductLower}}:cache:*").Single();
        TimeSpan? remaining = await database.KeyTimeToLiveAsync(redisKey);

        // Assert
        Assert.AreEqual("persistent", await cache.GetAsync<string, string>(key));
        Assert.IsNull(remaining);
    }

    /// <summary>
    /// 验证 Redis 返回命令错误时不会被误判为缓存未命中。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task GetAsync_WhenRedisReturnsAnError_PropagatesFailureAsync()
    {
        // Arrange
        const int Database = 5;
        using ServiceProvider services = BuildServices(Database);
        ICacheProvider cache = services.GetRequiredService<ICacheProvider>();
        IConnectionMultiplexer connection = GetCacheConnection(services);
        IDatabase database = connection.GetDatabase(Database);
        string key = Guid.NewGuid().ToString();
        CancellationToken cancellationToken = TestContext.CancellationToken;
        await cache.SetAsync(key, "original", cancellationToken: cancellationToken);
        RedisKey redisKey = connection.GetServer(connection.GetEndPoints().Single()).Keys(Database, "{{ProductLower}}:cache:*").Single();
        await database.KeyDeleteAsync(redisKey);
        await database.ListRightPushAsync(redisKey, "not-a-string");

        // Act
        RedisServerException exception = await Assert.ThrowsExactlyAsync<RedisServerException>(() =>
            cache.GetAsync<string, string>(key, cancellationToken));

        // Assert
        StringAssert.Contains(exception.Message, "WRONGTYPE");
    }

    /// <summary>
    /// 获取测试上下文，用于传递测试取消令牌。
    /// </summary>
    public TestContext TestContext { get; init; } = null!;

    private static ServiceProvider BuildServices(int database, string? provider = null, bool includeQueue = false)
    {
        string section = RedisCacheOptions.ConfigurationSectionName;
        Dictionary<string, string?> settings = new()
        {
            [$"{section}:ConnectionString"] = _redis.GetConnectionString(),
            [$"{section}:Database"] = database.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        if (provider is not null)
        {
            settings["{{Product}}:Providers:CacheProvider"] = provider;
        }

        if (includeQueue)
        {
            settings["{{Product}}:Providers:QueueProvider"] = "Redis";
            settings[$"{RedisQueueOptions.ConfigurationSectionName}:ConnectionString"] = _redis.GetConnectionString();
        }

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        ServiceCollection services = new();
        {{Product}}Builder gateway = services.Add{{Product}}(configuration).UseCache();
        if (includeQueue)
        {
            gateway.UseQueue();
        }

        return services.BuildServiceProvider();
    }

    private static IConnectionMultiplexer GetCacheConnection(IServiceProvider services) =>
        services.GetRequiredKeyedService<IConnectionMultiplexer>(RedisCacheOptions.ConfigurationSectionName);
}
