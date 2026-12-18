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
    private static readonly RedisContainer _redis = new RedisBuilder("redis:8.4-alpine").Build();
    private static readonly IOptions<RedisQueueOptions> _options = Options.Create(new RedisQueueOptions());
    private static readonly TimeSpan leaseDuration = TimeSpan.FromMinutes(2);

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
    public async Task Receive_WhenDefaultQueueHasItems_PreservesFifoAndRequiresConfirmationAsync()
    {
        // Arrange
        using ConnectionMultiplexer connection = await ConnectAsync();
        await using RedisQueueProvider<int> queue = new(connection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await queue.StartAsync();
        await queue.EnqueueAsync(10);
        await queue.EnqueueBatchAsync([20, 30, 0]);

        // Act
        QueueDelivery<int>? first = await queue.ReceiveAsync(leaseDuration, TimeSpan.Zero);
        IReadOnlyCollection<QueueDelivery<int>> batch = await queue.ReceiveBatchAsync(new QueueReceiveRequest
        {
            MaxBatchSize = 2,
            LeaseDuration = leaseDuration,
            WaitTimeout = TimeSpan.Zero
        });
        QueueDelivery<int>? zero = await queue.ReceiveAsync(leaseDuration, TimeSpan.Zero);
        QueueDelivery<int>? another = await queue.ReceiveAsync(leaseDuration, TimeSpan.Zero);

        // Assert
        Assert.IsNotNull(first);
        Assert.IsNotNull(zero);
        Assert.AreEqual(10, first.Item);
        CollectionAssert.AreEqual(new[] { 20, 30 }, batch.Select(delivery => delivery.Item).ToArray());
        Assert.AreEqual(0, zero.Item);
        Assert.IsNull(another);
        string[] receipts = [first.Receipt, .. batch.Select(delivery => delivery.Receipt), zero.Receipt];
        IReadOnlyCollection<string> completed = await queue.CompleteBatchAsync(receipts);
        CollectionAssert.AreEquivalent(receipts, completed.ToArray());
        Assert.IsFalse(await queue.CompleteAsync(first.Receipt));
        Assert.IsNull(await queue.ReceiveAsync(leaseDuration, TimeSpan.Zero));
    }

    /// <summary>
    /// 验证一个连接可领取和确认另一连接写入的队列，且不同名称和消息类型互不影响。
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
        string drainedName = Guid.NewBusinessId();
        string otherName = Guid.NewBusinessId();
        string emptyName = Guid.NewBusinessId();
        await writer.EnqueueBatchAsync(["first", "second"], drainedName);
        await writer.EnqueueAsync("other", otherName);
        await writer.EnqueueBatchAsync([], emptyName);
        await otherType.EnqueueAsync(42, otherName);

        // Act
        QueueDelivery<string>? first = await reader.ReceiveAsync(leaseDuration, TimeSpan.Zero, drainedName);
        QueueDelivery<string>? second = await writer.ReceiveAsync(leaseDuration, TimeSpan.Zero, drainedName);
        QueueDelivery<string>? other = await reader.ReceiveAsync(leaseDuration, TimeSpan.Zero, otherName);
        QueueDelivery<int>? otherTypeItem = await otherType.ReceiveAsync(leaseDuration, TimeSpan.Zero, otherName);

        // Assert
        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.IsNotNull(other);
        Assert.IsNotNull(otherTypeItem);
        Assert.AreEqual("first", first.Item);
        Assert.AreEqual("second", second.Item);
        Assert.AreEqual("other", other.Item);
        Assert.AreEqual(42, otherTypeItem.Item);
        Assert.IsTrue(await writer.CompleteAsync(first.Receipt, drainedName));
        Assert.IsTrue(await reader.CompleteAsync(second.Receipt, drainedName));
        Assert.IsTrue(await writer.CompleteAsync(other.Receipt, otherName));
        Assert.IsTrue(await otherType.CompleteAsync(otherTypeItem.Receipt, otherName));
        Assert.IsNull(await reader.ReceiveAsync(leaseDuration, TimeSpan.Zero, emptyName));
        Assert.IsNull(await writer.ReceiveAsync(leaseDuration, TimeSpan.Zero, drainedName));
    }

    /// <summary>
    /// 验证多个消费者争用同一队列时不会返回重复条目。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task ReceiveBatch_WhenConsumersCompete_ReturnsEachItemOnceUntilLeaseExpiresAsync()
    {
        // Arrange
        using ConnectionMultiplexer firstConnection = await ConnectAsync();
        using ConnectionMultiplexer secondConnection = await ConnectAsync();
        await using RedisQueueProvider<int> first = new(firstConnection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await using RedisQueueProvider<int> second = new(secondConnection, _options, NullLogger<RedisQueueProvider<int>>.Instance);
        await Task.WhenAll(first.StartAsync(), second.StartAsync());
        string name = Guid.NewBusinessId();
        int[] expected = Enumerable.Range(1, 100).ToArray();
        await first.EnqueueBatchAsync(expected, name);

        // Act
        QueueReceiveRequest request = new() { MaxBatchSize = 50, LeaseDuration = leaseDuration, WaitTimeout = TimeSpan.Zero };
        IReadOnlyCollection<QueueDelivery<int>>[] batches = await Task.WhenAll(first.ReceiveBatchAsync(request, name), second.ReceiveBatchAsync(request, name));

        // Assert
        QueueDelivery<int>[] deliveries = batches.SelectMany(batch => batch).ToArray();
        CollectionAssert.AreEquivalent(expected, deliveries.Select(delivery => delivery.Item).ToArray());
        Assert.IsNull(await second.ReceiveAsync(leaseDuration, TimeSpan.Zero, name));
        IReadOnlyCollection<string> completed = await first.CompleteBatchAsync(deliveries.Select(delivery => delivery.Receipt).ToArray(), name);
        Assert.HasCount(expected.Length, completed);
    }

    /// <summary>
    /// 验证等待中的消费者能读取随后入队的项目。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task Receive_WhenItemArrivesWhileWaiting_DeliversItemAsync()
    {
        // Arrange
        using ConnectionMultiplexer connection = await ConnectAsync();
        await using RedisQueueProvider<string> queue = new(connection, _options, NullLogger<RedisQueueProvider<string>>.Instance);
        await queue.StartAsync();
        string name = Guid.NewBusinessId();

        // Act
        Task<QueueDelivery<string>?> waiting = queue.ReceiveAsync(leaseDuration, TimeSpan.FromSeconds(5), name);
        bool finishedBeforeEnqueue = waiting.IsCompleted;
        await queue.EnqueueAsync("ready", name);
        QueueDelivery<string>? delivery = await waiting;

        // Assert
        Assert.IsFalse(finishedBeforeEnqueue);
        Assert.IsNotNull(delivery);
        Assert.AreEqual("ready", delivery.Item);
        Assert.IsTrue(await queue.CompleteAsync(delivery.Receipt, name));
    }

    /// <summary>
    /// 验证取消和超时都会结束等待，并且预先取消不会消费队列中的项目。
    /// </summary>
    /// <returns>表示测试操作的任务。</returns>
    [TestMethod]
    public async Task Receive_WhenCancelledOrTimedOut_DoesNotConsumeItemsAsync()
    {
        // Arrange
        using ConnectionMultiplexer connection = await ConnectAsync();
        await using RedisQueueProvider<string> queue = new(connection, _options, NullLogger<RedisQueueProvider<string>>.Instance);
        await queue.StartAsync();
        string name = Guid.NewBusinessId();
        using CancellationTokenSource cancellation = new();
        TimeSpan timeout = TimeSpan.FromMilliseconds(250);

        // Act
        Task<QueueDelivery<string>?> waiting = queue.ReceiveAsync(leaseDuration, TimeSpan.FromSeconds(10), name, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(5)));
        Stopwatch elapsed = Stopwatch.StartNew();
        QueueDelivery<string>? timedOut = await queue.ReceiveAsync(leaseDuration, timeout, name);
        elapsed.Stop();
        await queue.EnqueueAsync("unread", name);
        await Assert.ThrowsAsync<OperationCanceledException>(() => queue.ReceiveAsync(leaseDuration, TimeSpan.Zero, name, cancellation.Token));

        // Assert
        Assert.IsNull(timedOut);
        Assert.IsGreaterThanOrEqualTo(timeout - TimeSpan.FromMilliseconds(25), elapsed.Elapsed);
        QueueDelivery<string>? unread = await queue.ReceiveAsync(leaseDuration, TimeSpan.Zero, name);
        Assert.IsNotNull(unread);
        Assert.AreEqual("unread", unread.Item);
        Assert.IsTrue(await queue.CompleteAsync(unread.Receipt, name));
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
        string name = Guid.NewBusinessId();

        // Act
        await first.StopAsync();
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => first.EnqueueAsync("stopped", name));
        await first.StartAsync();
        await first.EnqueueAsync("restarted", name);
        QueueDelivery<string>? restarted = await first.ReceiveAsync(leaseDuration, TimeSpan.Zero, name);
        Assert.IsNotNull(restarted);
        Assert.IsTrue(await first.CompleteAsync(restarted.Receipt, name));
        await ((IAsyncDisposable)first).DisposeAsync();
        await second.EnqueueAsync(42, name);

        // Assert
        Assert.AreSame(first, services.GetRequiredService<IQueueProvider<string>>());
        Assert.IsNull(services.GetService<IConnectionMultiplexer>());
        Assert.AreEqual("restarted", restarted.Item);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => first.StartAsync());
        QueueDelivery<int>? secondDelivery = await second.ReceiveAsync(leaseDuration, TimeSpan.Zero, name);
        Assert.IsNotNull(secondDelivery);
        Assert.AreEqual(42, secondDelivery.Item);
        Assert.IsTrue(await second.CompleteAsync(secondDelivery.Receipt, name));
    }

    private static Task<ConnectionMultiplexer> ConnectAsync() => ConnectionMultiplexer.ConnectAsync(_redis.GetConnectionString());
}
