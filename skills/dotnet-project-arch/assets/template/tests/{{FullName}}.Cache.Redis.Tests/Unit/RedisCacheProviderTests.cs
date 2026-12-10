namespace {{FullName}}.Cache.Redis.Tests.Unit;

/// <summary>
/// 在不连接 Redis 的情况下验证缓存配置、注册选择和操作边界。
/// </summary>
[TestClass]
[TestCategory("Unit")]
public sealed class RedisCacheProviderTests
{
    /// <summary>
    /// 验证缺失端点、非法连接选项和数据库编号均被拒绝。
    /// </summary>
    /// <param name="setting">要覆盖的配置项。</param>
    /// <param name="value">非法配置值。</param>
    [TestMethod]
    [DataRow("ConnectionString", "")]
    [DataRow("ConnectionString", "abortConnect=false")]
    [DataRow("ConnectionString", "localhost:6379,connectTimeout=invalid")]
    [DataRow("Database", "-2")]
    public void AddRedisCache_WhenOptionsAreInvalid_RejectsConfiguration(string setting, string value)
    {
        // Arrange
        string section = RedisCacheOptions.ConfigurationSectionName;
        Dictionary<string, string?> settings = new()
        {
            [$"{section}:ConnectionString"] = "localhost:6379",
            [$"{section}:{setting}"] = value,
        };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using ServiceProvider services = new ServiceCollection().AddRedisCache(configuration).BuildServiceProvider();

        // Act
        OptionsValidationException exception = Assert.ThrowsExactly<OptionsValidationException>(() =>
            _ = services.GetRequiredService<IOptions<RedisCacheOptions>>().Value);

        // Assert
        StringAssert.Contains(exception.Message, $"{section}:{setting}");
    }

    /// <summary>
    /// 验证不支持的 Provider 类型不会回退为 Redis。
    /// </summary>
    [TestMethod]
    public void UseCache_WhenProviderIsUnsupported_RejectsRegistration()
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["{{Product}}:Providers:CacheProvider"] = "99" }).Build();
        ServiceCollection services = new();
        {{Product}}Builder builder = services.Add{{Product}}(configuration);

        // Act
        Assert.ThrowsExactly<NotSupportedException>(() => builder.UseCache());

        // Assert
        Assert.IsFalse(services.Any(descriptor => descriptor.ServiceType == typeof(ICacheProvider)));
    }

    /// <summary>
    /// 验证不足一毫秒的单次过期时长在访问 Redis 前被拒绝。
    /// </summary>
    /// <param name="expirationTicks">过期时长的时钟周期数。</param>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    [DataRow(-1L)]
    [DataRow(0L)]
    [DataRow(TimeSpan.TicksPerMillisecond - 1)]
    public async Task SetAsync_WhenExpirationIsLessThanOneMillisecond_RejectsBeforeRedisAsync(long expirationTicks)
    {
        // Arrange
        RedisCacheProvider cache = new(null!, Options.Create(new RedisCacheOptions()));
        TimeSpan expiration = TimeSpan.FromTicks(expirationTicks);

        // Act
        ArgumentOutOfRangeException exception = await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            cache.SetAsync("key", "value", expiration, CancellationToken.None));

        // Assert
        Assert.AreEqual(nameof(expiration), exception.ParamName);
    }

    /// <summary>
    /// 验证调用前已取消时不会访问 Redis 或继续校验键和值。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task CacheOperations_WhenTokenIsAlreadyCanceled_StopBeforeRedisAsync()
    {
        // Arrange
        IConnectionMultiplexer connection = null!;
        RedisCacheProvider cache = new(connection, Options.Create(new RedisCacheOptions()));
        CancellationToken cancellationToken = new(canceled: true);

        // Act
        Task<string?> read = cache.GetAsync<string, string>(null!, cancellationToken);
        Task write = cache.SetAsync<string, string>(null!, null!, cancellationToken: cancellationToken);
        Task remove = cache.RemoveAsync<string>(null!, cancellationToken);

        // Assert
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => read);
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => write);
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => remove);
    }
}
