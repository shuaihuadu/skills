// Copyright (c) {{Company}}. All rights reserved.

using System.Collections.Concurrent;
using {{FullName}}.Queue.Redis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Testcontainers.Redis;

namespace {{FullName}}.WebApi.Tests;

/// <summary>
/// 验证可靠领取、续租、部分结算、重试、死信与停机排空。
/// </summary>
[TestClass]
public sealed class QueueConsumerWorkerTests
{
    internal sealed class InMemoryQueueProvider<T> : IQueueProvider<T>
    {
        private readonly ConcurrentDictionary<string, ConcurrentQueue<T>> queues = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (string QueueName, T Item, DateTimeOffset ExpirationTime)> pending = new(StringComparer.Ordinal);
        private readonly Lock coordination = new();
        public bool FailOnEnqueue { get; set; }
        public bool FailOnStop { get; set; }
        public bool FailOnTransfer { get; set; }
        public bool RejectRenewal { get; set; }
        public bool FailOnRenewal { get; set; }
        public int CompleteLimit { get; set; } = int.MaxValue;
        public int TransferLimit { get; set; } = int.MaxValue;
        public TaskCompletionSource? CompletionGate { get; set; }
        public TaskCompletionSource Received { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource CompletionRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource TransferRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource RenewalRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondRenewalRequested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ConcurrentBag<string> Completed { get; } = [];
        public ConcurrentBag<QueueTransfer<T>> Transferred { get; } = [];
        public int RenewalCount;
        public int StartCount;
        public int StopCount;

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref this.StartCount);
            return Task.CompletedTask;
        }
        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref this.StopCount);
            cancellationToken.ThrowIfCancellationRequested();
            if (this.FailOnStop)
            {
                throw new TimeoutException("Simulated Provider stop timeout.");
            }
            return Task.CompletedTask;
        }

        public Task EnqueueAsync(T item, string? queueName = null, CancellationToken cancellationToken = default)
        {
            if (this.FailOnEnqueue)
            {
                throw new InvalidOperationException("Simulated Redis outage.");
            }

            this.GetQueue(queueName).Enqueue(item);
            return Task.CompletedTask;
        }

        public Task EnqueueBatchAsync(IEnumerable<T> items, string? queueName = null, CancellationToken cancellationToken = default)
        {
            if (this.FailOnEnqueue)
            {
                throw new InvalidOperationException("Simulated Redis outage.");
            }

            ConcurrentQueue<T> q = this.GetQueue(queueName);
            foreach (T item in items)
            {
                q.Enqueue(item);
            }

            return Task.CompletedTask;
        }

        public async Task<QueueDelivery<T>?> ReceiveAsync(TimeSpan leaseDuration, TimeSpan waitTimeout, string? queueName = null, CancellationToken cancellationToken = default)
        {
            IReadOnlyCollection<QueueDelivery<T>> deliveries = await this.ReceiveBatchAsync(new QueueReceiveRequest
            {
                MaxBatchSize = 1,
                LeaseDuration = leaseDuration,
                WaitTimeout = waitTimeout,
            }, queueName, cancellationToken);
            return deliveries.SingleOrDefault();
        }

        public Task<IReadOnlyCollection<QueueDelivery<T>>> ReceiveBatchAsync(QueueReceiveRequest request, string? queueName = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            List<QueueDelivery<T>> deliveries = [];
            lock (this.coordination)
            {
                string source = queueName ?? "default";
                foreach (KeyValuePair<string, (string QueueName, T Item, DateTimeOffset ExpirationTime)> entry in this.pending.ToArray())
                {
                    if (entry.Value.QueueName == source && entry.Value.ExpirationTime <= DateTimeOffset.UtcNow)
                    {
                        this.GetQueue(source).Enqueue(entry.Value.Item);
                        this.pending.Remove(entry.Key);
                    }
                }

                while (deliveries.Count < request.MaxBatchSize && this.GetQueue(source).TryDequeue(out T? item))
                {
                    string receipt = Guid.NewBusinessId();
                    DateTimeOffset expiration = DateTimeOffset.UtcNow + request.LeaseDuration;
                    this.pending.Add(receipt, (source, item, expiration));
                    deliveries.Add(new QueueDelivery<T> { Item = item, Receipt = receipt, LeaseExpirationTime = expiration });
                }
            }

            if (deliveries.Count > 0)
            {
                this.Received.TrySetResult();
            }
            return Task.FromResult<IReadOnlyCollection<QueueDelivery<T>>>(deliveries);
        }

        public async Task<bool> CompleteAsync(string receipt, string? queueName = null, CancellationToken cancellationToken = default) =>
            (await this.CompleteBatchAsync([receipt], queueName, cancellationToken)).Contains(receipt);

        public async Task<IReadOnlyCollection<string>> CompleteBatchAsync(IReadOnlyCollection<string> receipts, string? queueName = null, CancellationToken cancellationToken = default)
        {
            this.CompletionRequested.TrySetResult();
            if (this.CompletionGate is not null)
            {
                await this.CompletionGate.Task.WaitAsync(cancellationToken);
            }

            List<string> completed = [];
            lock (this.coordination)
            {
                foreach (string receipt in receipts.Take(this.CompleteLimit))
                {
                    if (this.IsOwned(receipt, queueName))
                    {
                        this.pending.Remove(receipt);
                        this.Completed.Add(receipt);
                        completed.Add(receipt);
                    }
                }
            }
            return completed;
        }

        public async Task<bool> RenewAsync(string receipt, TimeSpan leaseDuration, string? queueName = null, CancellationToken cancellationToken = default) =>
            (await this.RenewBatchAsync([receipt], leaseDuration, queueName, cancellationToken)).Contains(receipt);

        public Task<IReadOnlyCollection<string>> RenewBatchAsync(IReadOnlyCollection<string> receipts, TimeSpan leaseDuration, string? queueName = null, CancellationToken cancellationToken = default)
        {
            this.RenewalRequested.TrySetResult();
            if (Interlocked.Increment(ref this.RenewalCount) >= 2)
            {
                this.SecondRenewalRequested.TrySetResult();
            }
            if (this.FailOnRenewal)
            {
                throw new InvalidOperationException("Renewal result unknown.");
            }
            List<string> renewed = [];
            lock (this.coordination)
            {
                foreach (string receipt in receipts)
                {
                    if (!this.RejectRenewal && this.IsOwned(receipt, queueName))
                    {
                        (string source, T item, DateTimeOffset _) = this.pending[receipt];
                        this.pending[receipt] = (source, item, DateTimeOffset.UtcNow + leaseDuration);
                        renewed.Add(receipt);
                    }
                }
            }
            return Task.FromResult<IReadOnlyCollection<string>>(renewed);
        }

        public async Task<bool> TransferAsync(QueueTransfer<T> transfer, string? queueName = null, CancellationToken cancellationToken = default) =>
            (await this.TransferBatchAsync([transfer], queueName, cancellationToken)).Contains(transfer.Receipt);

        public Task<IReadOnlyCollection<string>> TransferBatchAsync(IReadOnlyCollection<QueueTransfer<T>> transfers, string? queueName = null, CancellationToken cancellationToken = default)
        {
            this.TransferRequested.TrySetResult();
            if (this.FailOnTransfer)
            {
                throw new InvalidOperationException("Transfer result unknown.");
            }
            List<string> transferred = [];
            lock (this.coordination)
            {
                foreach (QueueTransfer<T> transfer in transfers.Take(this.TransferLimit))
                {
                    if (this.IsOwned(transfer.Receipt, queueName))
                    {
                        this.GetQueue(transfer.TargetQueueName).Enqueue(transfer.Item);
                        this.pending.Remove(transfer.Receipt);
                        this.Transferred.Add(transfer);
                        transferred.Add(transfer.Receipt);
                    }
                }
            }
            return Task.FromResult<IReadOnlyCollection<string>>(transferred);
        }

        public int GetQueueCount(string? queueName = null)
        {
            lock (this.coordination)
            {
                return this.GetQueue(queueName).Count + this.pending.Values.Count(entry => entry.QueueName == (queueName ?? "default"));
            }
        }

        public List<T> Snapshot(string queueName) => [.. this.GetQueue(queueName)];

        private bool IsOwned(string receipt, string? queueName) =>
            this.pending.TryGetValue(receipt, out (string QueueName, T Item, DateTimeOffset ExpirationTime) entry)
            && entry.QueueName == (queueName ?? "default") && entry.ExpirationTime > DateTimeOffset.UtcNow;

        private ConcurrentQueue<T> GetQueue(string? queueName) =>
            this.queues.GetOrAdd(string.IsNullOrWhiteSpace(queueName) ? "default" : queueName, _ => new ConcurrentQueue<T>());
    }

    private sealed class DelegateHandler(Func<IReadOnlyList<QueueMessage>, CancellationToken, Task<IReadOnlyList<QueueMessage>>> handle) : IQueueMessageHandler
    {
        public QueueMessageType MessageType => QueueMessageType.Application;

        public Task<IReadOnlyList<QueueMessage>> HandleBatchAsync(IReadOnlyList<QueueMessage> messages, CancellationToken cancellationToken = default) =>
            handle(messages, cancellationToken);
    }

    private sealed class CapturingConsumerLogger : ILogger<QueueConsumerService>
    {
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            this.Entries.Enqueue((logLevel, formatter(state, exception)));
    }

    private static QueueMessage CreateMessage(int attemptCount = 0, DateTimeOffset? expirationTime = null) => new()
    {
        Id = Guid.NewBusinessId(),
        MessageType = QueueMessageType.Application,
        PayloadJson = "{}",
        CreatedTime = DateTimeOffset.UtcNow,
        AttemptCount = attemptCount,
        ExpirationTime = expirationTime,
    };

    private static QueueConsumerService CreateConsumer(
        IQueueProvider<QueueMessage> queue,
        ServiceProvider services,
        QueueConsumerTelemetry telemetry,
        ILogger<QueueConsumerService>? logger = null) => new(
            scopeFactory: services.GetRequiredService<IServiceScopeFactory>(),
            queueProvider: queue,
            options: Options.Create(new QueueConsumerOptions
            {
                QueueNames = [QueueConsumerOptions.ApplicationQueue],
                MaxConcurrentProcessing = 1,
                StartupDelay = TimeSpan.Zero,
                EmptyQueueDelay = TimeSpan.FromMilliseconds(10),
                RetryBaseDelay = TimeSpan.Zero,
                ShutdownDrainTimeout = TimeSpan.FromSeconds(5),
            }),
            logger: logger ?? NullLogger<QueueConsumerService>.Instance,
            telemetry: telemetry);

    private static ServiceProvider CreateServices(DelegateHandler? handler = null)
    {
        ServiceCollection services = new();
        if (handler is not null)
        {
            services.AddSingleton<IQueueMessageHandler>(handler);
        }
        return services.BuildServiceProvider();
    }

    [TestMethod]
    [TestCategory("Integration")]
    [DataRow("success")]
    [DataRow("retry")]
    [DataRow("dead-letter")]
    public async Task QueueConsumerService_WithRedis_ConfirmsOrTransfersOnlyAfterProcessing(string outcome)
    {
        // Arrange
        await using RedisContainer redis = new RedisBuilder("redis:8.4-alpine").Build();
        await redis.StartAsync();
        using ConnectionMultiplexer connection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        using ConnectionMultiplexer observerConnection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        IOptions<RedisQueueOptions> queueOptions = Options.Create(new RedisQueueOptions());
        await using RedisQueueProvider<QueueMessage> queue = new(connection, queueOptions, NullLogger<RedisQueueProvider<QueueMessage>>.Instance);
        await using RedisQueueProvider<QueueMessage> observer = new(observerConnection, queueOptions, NullLogger<RedisQueueProvider<QueueMessage>>.Instance);
        await Task.WhenAll(queue.StartAsync(), observer.StartAsync());
        QueueMessage message = CreateMessage(outcome == "dead-letter" ? 3 : 0);
        await queue.EnqueueAsync(message, QueueConsumerOptions.ApplicationQueue);
        TaskCompletionSource handlerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource handlerRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<int> attempts = [];
        DelegateHandler handler = new(async (messages, cancellationToken) =>
        {
            attempts.Add(messages[0].AttemptCount);
            if (outcome == "retry" && messages[0].AttemptCount == 0)
            {
                return messages;
            }

            handlerStarted.TrySetResult();
            await handlerRelease.Task.WaitAsync(cancellationToken);
            return outcome == "dead-letter" ? messages : [];
        });
        await using ServiceProvider services = CreateServices(handler);
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        RedisKey sourceStream = default;
        try
        {
            await handlerStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            IDatabase database = observerConnection.GetDatabase();
            IServer server = observerConnection.GetServer(observerConnection.GetEndPoints().Single());
            sourceStream = server.Keys().Single(key => database.KeyType(key) == RedisType.Stream);
            Assert.AreEqual(1L, await database.StreamLengthAsync(sourceStream));
            Assert.IsNull(await observer.ReceiveAsync(TimeSpan.FromMinutes(2), TimeSpan.Zero, QueueConsumerOptions.ApplicationQueue));
            Task stopping = consumer.StopAsync();
            Assert.IsFalse(stopping.IsCompleted);
            handlerRelease.TrySetResult();
            await stopping.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            handlerRelease.TrySetResult();
        }

        // Assert
        Assert.AreEqual(QueueConsumerStatus.Stopped, consumer.GetStatus());
        Assert.AreEqual(0L, await observerConnection.GetDatabase().StreamLengthAsync(sourceStream));
        CollectionAssert.AreEqual(outcome == "retry" ? new[] { 0, 1 } : new[] { message.AttemptCount }, attempts);
        Assert.IsNull(await observer.ReceiveAsync(TimeSpan.FromMinutes(2), TimeSpan.Zero, QueueConsumerOptions.ApplicationQueue));
        QueueDelivery<QueueMessage>? deadLetter = await observer.ReceiveAsync(TimeSpan.FromMinutes(2), TimeSpan.Zero, QueueConsumerOptions.DefaultDeadLetterQueue);
        if (outcome == "dead-letter")
        {
            Assert.IsNotNull(deadLetter);
            Assert.AreEqual(message.Id, deadLetter.Item.Id);
            Assert.AreEqual(4, deadLetter.Item.AttemptCount);
            Assert.IsTrue(await observer.CompleteAsync(deadLetter.Receipt, QueueConsumerOptions.DefaultDeadLetterQueue));
        }
        else
        {
            Assert.IsNull(deadLetter);
        }
    }

    [TestMethod]
    public async Task QueueConsumerService_WaitsForProcessingAndConfirmation_BeforeDraining()
    {
        // Arrange
        TaskCompletionSource handlerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource handlerRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        InMemoryQueueProvider<QueueMessage> queue = new() { CompletionGate = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        await queue.EnqueueAsync(CreateMessage(), QueueConsumerOptions.ApplicationQueue);
        DelegateHandler handler = new(async (_, cancellationToken) =>
        {
            handlerStarted.TrySetResult();
            await handlerRelease.Task.WaitAsync(cancellationToken);
            return [];
        });
        await using ServiceProvider services = CreateServices(handler);
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        try
        {
            await handlerStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsFalse(queue.CompletionRequested.Task.IsCompleted);
            Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
            handlerRelease.TrySetResult();
            await queue.CompletionRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Task stop = consumer.StopAsync();
            Assert.IsFalse(stop.IsCompleted);
            queue.CompletionGate.TrySetResult();
            await stop;
        }
        finally
        {
            handlerRelease.TrySetResult();
            queue.CompletionGate.TrySetResult();
        }

        // Assert
        Assert.AreEqual(1, queue.Completed.Count);
        Assert.AreEqual(0, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
        Assert.AreEqual(QueueConsumerStatus.Stopped, consumer.GetStatus());
    }

    [TestMethod]
    public async Task QueueConsumerService_PartialHandlerFailure_CompletesSuccessAndTransfersFailure()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new();
        QueueMessage success = CreateMessage();
        QueueMessage failure = CreateMessage(3);
        await queue.EnqueueBatchAsync([success, failure], QueueConsumerOptions.ApplicationQueue);
        await using ServiceProvider services = CreateServices(new((_, _) => Task.FromResult<IReadOnlyList<QueueMessage>>([failure])));
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        await queue.TransferRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(1, queue.Completed.Count);
        Assert.AreEqual(1, queue.Transferred.Count);
        Assert.AreEqual(failure.Id, queue.Transferred.Single().Item.Id);
        Assert.AreEqual(4, queue.Transferred.Single().Item.AttemptCount);
        Assert.AreEqual(0, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
        Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.DefaultDeadLetterQueue));
    }

    [TestMethod]
    public async Task QueueConsumerService_Retry_TransfersBackToSourceBeforeNextProcessing()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new();
        await queue.EnqueueAsync(CreateMessage(), QueueConsumerOptions.ApplicationQueue);
        DelegateHandler handler = new((messages, _) => Task.FromResult<IReadOnlyList<QueueMessage>>(messages[0].AttemptCount == 0 ? messages : []));
        await using ServiceProvider services = CreateServices(handler);
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        await queue.CompletionRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(1, queue.Transferred.Count);
        Assert.AreEqual(QueueConsumerOptions.ApplicationQueue, queue.Transferred.Single().TargetQueueName);
        Assert.AreEqual(1, queue.Transferred.Single().Item.AttemptCount);
        Assert.AreEqual(1, queue.Completed.Count);
        Assert.AreEqual(0, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
    }

    [TestMethod]
    public async Task QueueConsumerService_TransferOutcomeUnknown_DoesNotFallbackToDeadLetter()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new() { FailOnTransfer = true };
        await queue.EnqueueAsync(CreateMessage(), QueueConsumerOptions.ApplicationQueue);
        await using ServiceProvider services = CreateServices(new((messages, _) => Task.FromResult(messages)));
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        await queue.TransferRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(0, queue.Completed.Count);
        Assert.AreEqual(0, queue.Transferred.Count);
        Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
        Assert.AreEqual(0, queue.GetQueueCount(QueueConsumerOptions.DefaultDeadLetterQueue));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task QueueConsumerService_RenewalRejectedOrUnknown_DoesNotProcessOrSettle(bool unknown)
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new() { RejectRenewal = !unknown, FailOnRenewal = unknown };
        await queue.EnqueueAsync(CreateMessage(), QueueConsumerOptions.ApplicationQueue);
        int handlerCalls = 0;
        DelegateHandler handler = new((_, _) =>
        {
            Interlocked.Increment(ref handlerCalls);
            return Task.FromResult<IReadOnlyList<QueueMessage>>([]);
        });
        await using ServiceProvider services = CreateServices(handler);
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        CapturingConsumerLogger logger = new();
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry, logger);

        // Act
        await consumer.StartAsync();
        await queue.RenewalRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(0, handlerCalls);
        Assert.AreEqual(0, queue.Completed.Count);
        Assert.AreEqual(0, queue.Transferred.Count);
        Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.Level == LogLevel.Warning));
        Assert.IsFalse(logger.Entries.Any(entry => entry.Level == LogLevel.Error));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task QueueConsumerService_PartialSettlement_LeavesUnsettledMessagesInSource(bool transfer)
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new() { CompleteLimit = 1, TransferLimit = 1 };
        await queue.EnqueueBatchAsync([CreateMessage(3), CreateMessage(3)], QueueConsumerOptions.ApplicationQueue);
        await using ServiceProvider services = CreateServices(new((messages, _) => Task.FromResult<IReadOnlyList<QueueMessage>>(transfer ? messages : [])));
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        CapturingConsumerLogger logger = new();
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry, logger);

        // Act
        await consumer.StartAsync();
        await (transfer ? queue.TransferRequested.Task : queue.CompletionRequested.Task).WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
        Assert.AreEqual(transfer ? 0 : 1, queue.Completed.Count);
        Assert.AreEqual(transfer ? 1 : 0, queue.Transferred.Count);
        Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Warning
            && entry.Message.Contains("RequestedCount=2, SettledCount=1, UnsettledCount=1", StringComparison.Ordinal)));
        Assert.IsFalse(logger.Entries.Any(entry => entry.Message.StartsWith("Queue batch stopped", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task QueueConsumerService_ExpiredBatchCompletesSynchronously_DoesNotLeaveRegisteredTask()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new();
        await queue.EnqueueBatchAsync(Enumerable.Range(0, 300).Select(_ => CreateMessage(expirationTime: DateTimeOffset.UtcNow.AddMinutes(-1))), QueueConsumerOptions.ApplicationQueue);
        await using ServiceProvider services = CreateServices();
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        await queue.CompletionRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        ConcurrentDictionary<long, Task> active = (ConcurrentDictionary<long, Task>)typeof(QueueConsumerService)
            .GetField("_activeTasks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(consumer)!;
        Assert.AreEqual(0, active.Count);
        Assert.IsTrue(queue.Completed.Count > 0);
        Assert.AreEqual(QueueConsumerStatus.Stopped, consumer.GetStatus());
    }

    [TestMethod]
    public async Task QueueConsumerService_MissingHandler_TransfersToDeadLetterWithoutCompletion()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new();
        await queue.EnqueueAsync(CreateMessage(), QueueConsumerOptions.ApplicationQueue);
        await using ServiceProvider services = CreateServices();
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry);

        // Act
        await consumer.StartAsync();
        await queue.TransferRequested.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(0, queue.Completed.Count);
        Assert.AreEqual(1, queue.Transferred.Count);
        Assert.AreEqual(QueueConsumerOptions.DefaultDeadLetterQueue, queue.Transferred.Single().TargetQueueName);
    }

    [TestMethod]
    public async Task QueueConsumerService_LongProcessing_RenewsAndCancelsWhenOwnershipIsLost()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new();
        await queue.EnqueueAsync(CreateMessage(), QueueConsumerOptions.ApplicationQueue);
        TaskCompletionSource handlerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource handlerCancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        DelegateHandler handler = new(async (_, cancellationToken) =>
        {
            handlerStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                handlerCancelled.TrySetResult();
                throw;
            }
            return [];
        });
        await using ServiceProvider services = CreateServices(handler);
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        CapturingConsumerLogger logger = new();
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry, logger);

        // Act
        await consumer.StartAsync();
        await handlerStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        queue.RejectRenewal = true;
        await queue.SecondRenewalRequested.Task.WaitAsync(TimeSpan.FromSeconds(40));
        await handlerCancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await consumer.StopAsync();

        // Assert
        Assert.IsTrue(queue.RenewalCount >= 2);
        Assert.AreEqual(0, queue.Completed.Count);
        Assert.AreEqual(0, queue.Transferred.Count);
        Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.ApplicationQueue));
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.Level == LogLevel.Warning));
        Assert.IsFalse(logger.Entries.Any(entry => entry.Level == LogLevel.Error));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task QueueConsumerService_StopFailure_LogsActualCauseAsync(bool callerCancelled)
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new() { FailOnStop = !callerCancelled };
        await using ServiceProvider services = CreateServices();
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        CapturingConsumerLogger logger = new();
        await using QueueConsumerService consumer = CreateConsumer(queue, services, telemetry, logger);
        await consumer.StartAsync();

        // Act
        await consumer.StopAsync(new CancellationToken(callerCancelled));

        // Assert
        Assert.AreEqual(QueueConsumerStatus.Faulted, consumer.GetStatus());
        if (callerCancelled)
        {
            Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("stop cancelled by caller", StringComparison.Ordinal)));
            Assert.IsFalse(logger.Entries.Any(entry => entry.Level >= LogLevel.Warning));
        }
        else
        {
            Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("failed to stop. Stage=StopProvider", StringComparison.Ordinal)));
        }
        Assert.IsFalse(logger.Entries.Any(entry => entry.Message.Contains("stop timed out", StringComparison.Ordinal)));
    }

    /// <summary>
    /// 验证超过最大重试次数的毒丸消息会被转入死信队列。
    /// </summary>
    [TestMethod]
    public async Task QueueConsumerService_WhenHandlerFailsBeyondMaxRetries_MovesMessageToDeadLetter()
    {
        // Arrange
        InMemoryQueueProvider<QueueMessage> queue = new();
        using QueueConsumerTelemetry telemetry = new(NullLogger<QueueConsumerTelemetry>.Instance);
        QueueMessage message = CreateMessage(attemptCount: 1);
        await queue.EnqueueAsync(message, QueueConsumerOptions.ApplicationQueue);

        ServiceCollection services = new();
        services.AddSingleton<IQueueMessageHandler>(new DelegateHandler((_, _) => throw new InvalidOperationException("Simulated business failure.")));
        services.AddLogging();
        await using ServiceProvider sp = services.BuildServiceProvider();

        QueueConsumerOptions opts = new()
        {
            QueueNames = [QueueConsumerOptions.ApplicationQueue],
            MaxRetryAttempts = 1,
            StartupDelay = TimeSpan.Zero,
            EmptyQueueDelay = TimeSpan.FromMilliseconds(20),
            RetryBaseDelay = TimeSpan.FromMilliseconds(10),
            ShutdownDrainTimeout = TimeSpan.FromSeconds(5),
        };

        await using QueueConsumerService consumer = new(
            scopeFactory: sp.GetRequiredService<IServiceScopeFactory>(),
            queueProvider: queue,
            options: Options.Create(opts),
            logger: NullLogger<QueueConsumerService>.Instance,
            telemetry: telemetry);

        // Act
        await consumer.StartAsync();
        for (int i = 0; i < 50 && queue.GetQueueCount(QueueConsumerOptions.DefaultDeadLetterQueue) < 1; i++)
        {
            await Task.Delay(25);
        }

        await consumer.StopAsync();

        // Assert
        Assert.AreEqual(1, queue.GetQueueCount(QueueConsumerOptions.DefaultDeadLetterQueue));
        QueueMessage dead = queue.Snapshot(QueueConsumerOptions.DefaultDeadLetterQueue)[0];
        Assert.AreEqual(message.Id, dead.Id);
        Assert.IsFalse(string.IsNullOrWhiteSpace(dead.LastError));
    }
}
