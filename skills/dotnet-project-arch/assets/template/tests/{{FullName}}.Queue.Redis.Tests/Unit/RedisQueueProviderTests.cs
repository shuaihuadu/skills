namespace {{FullName}}.Queue.Redis.Tests.Unit;

/// <summary>
/// 验证 Redis 队列的配置约束，不建立 Redis 连接。
/// </summary>
[TestClass]
[TestCategory("Unit")]
public sealed class RedisQueueProviderTests
{
    /// <summary>
    /// 验证缺失连接字符串和非法数据库编号会被拒绝。
    /// </summary>
    /// <param name="setting">要覆盖的配置项。</param>
    /// <param name="value">非法配置值。</param>
    [TestMethod]
    [DataRow("ConnectionString", "")]
    [DataRow("Database", "-2")]
    public void AddRedisQueue_WhenOptionsAreInvalid_RejectsConfiguration(string setting, string value)
    {
        // Arrange
        string section = RedisQueueOptions.ConfigurationSectionName;
        Dictionary<string, string?> settings = new()
        {
            [$"{section}:ConnectionString"] = "localhost:6379",
            [$"{section}:{setting}"] = value,
        };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using ServiceProvider services = new ServiceCollection().AddRedisQueue(configuration).BuildServiceProvider();

        // Act
        OptionsValidationException exception = Assert.ThrowsExactly<OptionsValidationException>(() =>
            _ = services.GetRequiredService<IOptions<RedisQueueOptions>>().Value);

        // Assert
        StringAssert.Contains(exception.Message, $"{section}:{setting}");
    }
}
