// Copyright (c) {{Company}}. All rights reserved.

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace {{FullName}}.Queue.Redis.Tests.Integration;

/// <summary>
/// 使用独立 Redis 容器验证队列契约。
/// </summary>
[TestClass]
[TestCategory("Integration")]
public sealed class RedisQueueProviderTests
{
    private static readonly RedisContainer _redis = new RedisBuilder("redis:7.4-alpine").Build();
    private static readonly IOptions<RedisQueueOptions> _options = Options.Create(new RedisQueueOptions());

    /// <summary>
    /// 启动队列测试专用的 Redis。
    /// </summary>
    /// <param name="context">测试上下文。</param>
    /// <returns>表示容器启动的任务。</returns>
    [ClassInitialize]
    public static Task StartRedisAsync(TestContext context) => _redis.StartAsync(context.CancellationToken);

    /// <summary>
    /// 释放队列测试专用的 Redis。
    /// </summary>
    /// <returns>表示容器释放的任务。</returns>
    [ClassCleanup]
    public static Task StopRedisAsync() => _redis.DisposeAsync().AsTask();

    /// <summary>
    /// 验证默认队列的单条与批量操作遵循 FIFO，且可区分真实零值和空队列。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task Dequeue_WhenDefaultQueueHasItems_PreservesFifoAndDistinguishesEmptyAsync()
    {
        // Arrange
        using ConnectionMultiplexer connection = await ConnectAsync();
        await using RedisQueueProvider<int> queue = new(connection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await queue.StartAsync();
        await queue.EnqueueAsync(10);
        await queue.EnqueueBatchAsync([20, 30, 0]);

        // Act
        int count = queue.GetQueueCount();
        int peek = await queue.PeekAsync();
        int first = await queue.DequeueAsync();
        IReadOnlyCollection<int> batch = await queue.DequeueBatchAsync(2);
        bool hasZero = queue.TryDequeue(out int zero);
        bool hasAnother = queue.TryDequeue(out _);

        // Assert
        Assert.AreEqual(4, count);
        Assert.AreEqual(10, peek);
        Assert.AreEqual(10, first);
        CollectionAssert.AreEqual(new[] { 20, 30 }, batch.ToArray());
        Assert.IsTrue(hasZero);
        Assert.AreEqual(0, zero);
        Assert.IsFalse(hasAnother);
        Assert.AreEqual(0, queue.GetQueueCount());
    }

    /// <summary>
    /// 验证一个连接可读取和清空另一连接写入的队列，且不同名称和消息类型互不影响。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task Queues_WhenAccessedFromDifferentConnections_AreSharedAndIsolatedByNameAndTypeAsync()
    {
        // Arrange
        using ConnectionMultiplexer writerConnection = await ConnectAsync();
        using ConnectionMultiplexer readerConnection = await ConnectAsync();
        await using RedisQueueProvider<string> writer = new(writerConnection, _options, NullLogger<RedisQueueProvider<string>>.Instance);
        await using RedisQueueProvider<string> reader = new(readerConnection, _options, NullLogger<RedisQueueProvider<string>>.Instance);
        await using RedisQueueProvider<int> otherType = new(readerConnection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await Task.WhenAll(writer.StartAsync(), reader.StartAsync(), otherType.StartAsync());
        string drainedName = Guid.NewGuid().ToString();
        string clearedName = Guid.NewGuid().ToString();
        string emptyName = Guid.NewGuid().ToString();
        await writer.EnqueueBatchAsync(["first", "second"], drainedName);
        await writer.EnqueueAsync("clear", clearedName);
        await writer.EnqueueBatchAsync([], emptyName);
        await otherType.EnqueueAsync(42, clearedName);

        // Act
        int countBeforeDequeue = reader.GetQueueCount(drainedName);
        string? first = await reader.DequeueAsync(drainedName);
        int countBeforeClear = writer.GetQueueCount(clearedName);
        await reader.ClearAsync(clearedName);
        IReadOnlyCollection<string> remaining = await reader.DequeueBatchAsync(10, drainedName);
        int otherTypeItem = await otherType.DequeueAsync(clearedName);

        // Assert
        Assert.AreEqual(2, countBeforeDequeue);
        Assert.AreEqual("first", first);
        Assert.AreEqual(1, countBeforeClear);
        CollectionAssert.AreEqual(new[] { "second" }, remaining.ToArray());
        Assert.AreEqual(0, writer.GetQueueCount(drainedName));
        Assert.AreEqual(0, writer.GetQueueCount(clearedName));
        Assert.AreEqual(0, reader.GetQueueCount(emptyName));
        Assert.AreEqual(42, otherTypeItem);
    }

    /// <summary>
    /// 验证多个消费者争用同一队列时不会返回重复条目。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task DequeueBatch_WhenConsumersCompete_ReturnsEachItemOnceAsync()
    {
        // Arrange
        using ConnectionMultiplexer firstConnection = await ConnectAsync();
        using ConnectionMultiplexer secondConnection = await ConnectAsync();
        await using RedisQueueProvider<int> first = new(firstConnection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await using RedisQueueProvider<int> second = new(secondConnection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await Task.WhenAll(first.StartAsync(), second.StartAsync());
        string name = Guid.NewGuid().ToString();
        int[] expected = Enumerable.Range(1, 100).ToArray();
        await first.EnqueueBatchAsync(expected, name);

        // Act
        IReadOnlyCollection<int>[] batches = await Task.WhenAll(first.DequeueBatchAsync(50, name), second.DequeueBatchAsync(50, name));

        // Assert
        CollectionAssert.AreEquivalent(expected, batches.SelectMany(batch => batch).ToArray());
        Assert.AreEqual(0, first.GetQueueCount(name));
    }

    /// <summary>
    /// 验证等待中的消费者能读取随后入队的项目。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task BlockingDequeue_WhenItemArrivesWhileWaiting_TakesItemAsync()
    {
        // Arrange
        using ConnectionMultiplexer connection = await ConnectAsync();
        await using RedisQueueProvider<string> queue = new(connection, _options, NullLogger<RedisQueueProvider<string>>.Instance);
        await queue.StartAsync();
        string name = Guid.NewGuid().ToString();

        // Act
        Task<string?> waiting = queue.BlockingDequeueAsync(name, TimeSpan.FromSeconds(5));
        await Task.Delay(TimeSpan.FromMilliseconds(150));
        bool finishedBeforeEnqueue = waiting.IsCompleted;
        await queue.EnqueueAsync("ready", name);
        string? item = await waiting;

        // Assert
        Assert.IsFalse(finishedBeforeEnqueue);
        Assert.AreEqual("ready", item);
        Assert.AreEqual(0, queue.GetQueueCount(name));
    }

    /// <summary>
    /// 验证取消和超时都会结束等待，并且预先取消不会消费队列中的项目。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task BlockingDequeue_WhenCancelledOrTimedOut_ReturnsDefaultAsync()
    {
        // Arrange
        using ConnectionMultiplexer connection = await ConnectAsync();
        await using RedisQueueProvider<string> queue = new(connection, _options, NullLogger<RedisQueueProvider<string>>.Instance);
        await queue.StartAsync();
        string name = Guid.NewGuid().ToString();
        using CancellationTokenSource cancellation = new();
        TimeSpan timeout = TimeSpan.FromMilliseconds(250);

        // Act
        Task<string?> waiting = queue.BlockingDequeueAsync(name, TimeSpan.FromSeconds(10), cancellation.Token);
        cancellation.Cancel();
        string? cancelled = await waiting.WaitAsync(TimeSpan.FromSeconds(5));
        Stopwatch elapsed = Stopwatch.StartNew();
        string? timedOut = await queue.BlockingDequeueAsync(name, timeout);
        elapsed.Stop();
        await queue.EnqueueAsync("unread", name);
        string? preCancelled = await queue.BlockingDequeueAsync(name, cancellationToken: cancellation.Token);

        // Assert
        Assert.IsNull(cancelled);
        Assert.IsNull(timedOut);
        Assert.IsNull(preCancelled);
        Assert.IsGreaterThanOrEqualTo(timeout - TimeSpan.FromMilliseconds(25), elapsed.Elapsed);
        Assert.AreEqual("unread", await queue.DequeueAsync(name));
    }

    /// <summary>
    /// 验证 DI 注册的闭合泛型队列在单个实例停用后仍可使用共享连接。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task AddRedisQueue_WhenProviderIsStoppedOrDisposed_LeavesSharedConnectionAvailableAsync()
    {
        // Arrange
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{RedisQueueOptions.ConfigurationSectionName}:ConnectionString"] = _redis.GetConnectionString()
        }).Build();
        await using ServiceProvider services = new ServiceCollection()
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddRedisQueue(configuration)
            .BuildServiceProvider();
        IQueueProvider<string> first = services.GetRequiredService<IQueueProvider<string>>();
        IQueueProvider<int> second = services.GetRequiredService<IQueueProvider<int>>();
        await Task.WhenAll(first.StartAsync(), second.StartAsync());
        string name = Guid.NewGuid().ToString();

        // Act
        await first.StopAsync();
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => first.EnqueueAsync("stopped", name));
        await first.StartAsync();
        await first.EnqueueAsync("restarted", name);
        string? restarted = await first.DequeueAsync(name);
        await ((IAsyncDisposable)first).DisposeAsync();
        await second.EnqueueAsync(42, name);

        // Assert
        Assert.AreSame(first, services.GetRequiredService<IQueueProvider<string>>());
        Assert.IsNull(services.GetService<IConnectionMultiplexer>());
        Assert.AreEqual("restarted", restarted);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => first.StartAsync());
        Assert.AreEqual(42, await second.DequeueAsync(name));
    }

    private static Task<ConnectionMultiplexer> ConnectAsync() => ConnectionMultiplexer.ConnectAsync(_redis.GetConnectionString());
}
