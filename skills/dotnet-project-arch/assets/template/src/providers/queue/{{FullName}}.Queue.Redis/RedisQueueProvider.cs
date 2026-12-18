// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Queue.Redis;

/// <summary>
/// 基于 Redis Streams 的至少一次交付队列提供程序。
/// </summary>
/// <remarks>
/// 同类型队列使用同一 Redis 哈希槽，交付凭据由 Redis 自动到期，修改通过原生条件事务保护。
/// 每个队列使用一个共享竞争消费组；确认或转移成功后清理源消息，不裁剪未完成消息。
/// Pub/Sub 只用于唤醒等待者，通知丢失时由轮询兜底。业务处理仍需幂等。
/// </remarks>
/// <typeparam name="T">队列中存储的数据类型。</typeparam>
public class RedisQueueProvider<T>(
    [FromKeyedServices(RedisQueueOptions.ConfigurationSectionName)] IConnectionMultiplexer connection,
    IOptions<RedisQueueOptions> options,
    ILogger<RedisQueueProvider<T>> logger) : IQueueProvider<T>, IAsyncDisposable
{
    private const string DefaultQueueName = "default";
    private const int Stopped = 0;
    private const int Started = 1;
    private const int Disposed = 2;

    private const int EnqueueChunkSize = 1000;
    private const int MaxReceiveBatch = 1000;
    private const string ConsumerGroup = "{{ProductLower}}";
    private const string ConsumerName = "delivery";

    private static readonly Version minimumServerVersion = new(8, 4);

    // 兜底轮询间隔：防止错过 Pub/Sub 通知（重连、订阅之前发出的通知等）。
    private static readonly TimeSpan fallbackPoll = TimeSpan.FromSeconds(1);

    // 注意：以下静态字段的声明顺序不能调整，后一个依赖前一个。
    private static readonly string keyPrefix = CreateKeyPrefix();
    private static readonly RedisChannel signalChannel = RedisChannel.Literal($"{keyPrefix}signal");

    // 生命周期锁：保证 Start / Stop / Dispose 的状态转换和订阅操作不会交错执行。
    private readonly SemaphoreSlim _lifecycle = new(1, 1);

    // 正在阻塞等待的消费者：键是等待信号，值是它等待的队列名。
    private readonly ConcurrentDictionary<TaskCompletionSource, string> _waiters = new();

    private Action<RedisChannel, RedisValue>? _handler;
    private int _state;

    /// <inheritdoc />
    public async Task<QueueDelivery<T>?> ReceiveAsync(TimeSpan leaseDuration, TimeSpan waitTimeout, string? queueName = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<QueueDelivery<T>> deliveries = await this.ReceiveBatchAsync(new QueueReceiveRequest
        {
            MaxBatchSize = 1,
            LeaseDuration = leaseDuration,
            WaitTimeout = waitTimeout
        }, queueName, cancellationToken).ConfigureAwait(false);
        return deliveries.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<QueueDelivery<T>>> ReceiveBatchAsync(QueueReceiveRequest request, string? queueName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.MaxBatchSize);
        _ = GetLeaseMilliseconds(request.LeaseDuration);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.WaitTimeout, TimeSpan.Zero);
        string name = ResolveQueueName(queueName);
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
            // 先登记等待者再读取消息，避免通知恰好落在读取与等待之间。
            this._waiters[waiter] = name;
            try
            {
                List<QueueDelivery<T>> deliveries = await this.ReceiveAvailableAsync(name, request.MaxBatchSize,
                    request.LeaseDuration, cancellationToken).ConfigureAwait(false);

                if (deliveries.Count > 0)
                {
                    RedisQueueTelemetry.Received.Add(deliveries.Count, CreateTags(name));
                    logger.Received(name, deliveries.Count);
                    return deliveries;
                }

                TimeSpan remaining = request.WaitTimeout - Stopwatch.GetElapsedTime(start);
                if (remaining <= TimeSpan.Zero)
                {
                    return [];
                }

                await WaitForSignalAsync(waiter.Task, remaining < fallbackPoll ? remaining : fallbackPoll, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                this._waiters.TryRemove(waiter, out _);
            }
        }
    }

    /// <inheritdoc />
    public async Task<bool> CompleteAsync(string receipt, string? queueName = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<string> completed = await this.CompleteBatchAsync([receipt], queueName, cancellationToken).ConfigureAwait(false);
        return completed.Count == 1;
    }

    /// <inheritdoc />
    public Task<IReadOnlyCollection<string>> CompleteBatchAsync(IReadOnlyCollection<string> receipts, string? queueName = null, CancellationToken cancellationToken = default)
    {
        return this.ChangeDeliveriesAsync(receipts, null, queueName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> RenewAsync(string receipt, TimeSpan leaseDuration, string? queueName = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<string> renewed = await this.RenewBatchAsync([receipt], leaseDuration, queueName, cancellationToken).ConfigureAwait(false);
        return renewed.Count == 1;
    }

    /// <inheritdoc />
    public Task<IReadOnlyCollection<string>> RenewBatchAsync(IReadOnlyCollection<string> receipts, TimeSpan leaseDuration, string? queueName = null, CancellationToken cancellationToken = default)
    {
        _ = GetLeaseMilliseconds(leaseDuration);
        return this.ChangeDeliveriesAsync(receipts, leaseDuration, queueName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TransferAsync(QueueTransfer<T> transfer, string? queueName = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<string> transferred = await this.TransferBatchAsync([transfer], queueName, cancellationToken).ConfigureAwait(false);
        return transferred.Count == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyCollection<string>> TransferBatchAsync(IReadOnlyCollection<QueueTransfer<T>> transfers, string? queueName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transfers);
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();
        _ = this.GetStartedDatabase();
        List<(string Receipt, string Target, RedisValue Payload)> prepared = [];
        HashSet<string> uniqueReceipts = [with(StringComparer.Ordinal)];
        // 整批校验和序列化完成后才写入，避免输入错误造成前半批已转移。
        foreach (QueueTransfer<T> transfer in transfers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(transfer);
            ArgumentException.ThrowIfNullOrWhiteSpace(transfer.Receipt);
            ArgumentException.ThrowIfNullOrWhiteSpace(transfer.TargetQueueName);
            ArgumentNullException.ThrowIfNull(transfer.Item);
            if (!uniqueReceipts.Add(transfer.Receipt))
            {
                throw new ArgumentException("Transfers must not contain duplicate receipts.", nameof(transfers));
            }

            prepared.Add((transfer.Receipt, transfer.TargetQueueName, JsonSerializer.SerializeToUtf8Bytes(transfer.Item)));
        }

        List<string> results = [];
        foreach ((string receipt, string target, RedisValue payload) in prepared)
        {
            if (await this.ChangeDeliveryAsync(name, receipt, null, target, payload, cancellationToken).ConfigureAwait(false))
            {
                results.Add(receipt);
                this.Notify(target);
                RedisQueueTelemetry.Enqueued.Add(1, CreateTags(target));
            }
        }

        return results;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await this._lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            int previous = Interlocked.Exchange(ref this._state, Disposed);
            if (previous == Disposed)
            {
                return;
            }

            if (previous == Started)
            {
                await this.UnsubscribeAsync().ConfigureAwait(false);
            }

            // 唤醒所有阻塞中的消费者，它们会在下一次检查时收到 ObjectDisposedException。
            this.Wake(null);
            GC.SuppressFinalize(this);
        }
        finally
        {
            this._lifecycle.Release();
        }
    }

    /// <inheritdoc />
    public Task EnqueueAsync(T item, string? queueName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        return this.EnqueueBatchAsync([item], queueName, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// 所有消息会先全部序列化再写入，序列化失败不会产生部分写入。
    /// 写入按 <see cref="EnqueueChunkSize"/> 条分块，每一块是原子的，整批不保证原子。
    /// </remarks>
    public async Task EnqueueBatchAsync(IEnumerable<T> items, string? queueName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase database = this.GetStartedDatabase();

        List<RedisValue> payloads = [];
        foreach (T item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item is null)
            {
                throw new ArgumentException("Items must not contain null.", nameof(items));
            }

            payloads.Add(JsonSerializer.SerializeToUtf8Bytes(item));
        }

        if (payloads.Count == 0)
        {
            return;
        }

        RedisKey itemsKey = GetItemsKey(name);
        try
        {
            for (int offset = 0; offset < payloads.Count; offset += EnqueueChunkSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ITransaction transaction = database.CreateTransaction();
                transaction.AddCondition(Condition.StreamLengthGreaterThan(itemsKey, -1));
                List<Task<RedisValue>> writes = [];
                foreach (RedisValue payload in payloads.GetRange(offset, Math.Min(EnqueueChunkSize, payloads.Count - offset)))
                {
                    writes.Add(transaction.StreamAddAsync(itemsKey, "payload", payload));
                }

                if (!await transaction.ExecuteAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
                {
                    throw new InvalidOperationException("The queue changed while enqueueing messages.");
                }

                await Task.WhenAll(writes).WaitAsync(cancellationToken).ConfigureAwait(false);
                RedisQueueTelemetry.Enqueued.Add(writes.Count, CreateTags(name));
                this.Notify(name);
            }
        }
        catch (Exception ex) when (ex is RedisException or InvalidOperationException)
        {
            logger.EnqueueFailed(ex, name, payloads.Count);
            throw;
        }

        logger.Enqueued(name, payloads.Count);
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await this._lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            int state = Volatile.Read(ref this._state);
            ObjectDisposedException.ThrowIf(state == Disposed, this);
            if (state == Started)
            {
                return; // 幂等：重复启动直接返回
            }

            try
            {
                int databaseIndex = options.Value.Database;

                // PingAsync 本身无法取消，WaitAsync 只是让调用方不再等待。
                await connection.GetDatabase(databaseIndex).PingAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
                this.EnsureServerVersion();
                this._handler ??= this.OnSignal;
                await connection.GetSubscriber().SubscribeAsync(signalChannel, this._handler).ConfigureAwait(false);
                Volatile.Write(ref this._state, Started);
                logger.Started(typeof(T).Name, databaseIndex);
            }
            catch (Exception ex) when (ex is RedisException or NotSupportedException)
            {
                logger.StartFailed(ex, typeof(T).Name);
                throw;
            }
        }
        finally
        {
            this._lifecycle.Release();
        }
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await this._lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Interlocked.CompareExchange(ref this._state, Stopped, Started) != Started)
            {
                return;
            }

            await this.UnsubscribeAsync().ConfigureAwait(false);

            // 唤醒阻塞中的消费者；它们的下一次轮询会因为提供程序已停止而抛出 InvalidOperationException。
            this.Wake(null);
            logger.Stopped(typeof(T).Name);
        }
        finally
        {
            this._lifecycle.Release();
        }
    }

    private static async Task WaitForSignalAsync(Task signal, TimeSpan delay, CancellationToken cancellationToken = default)
    {
        // 只保护这一处等待：RedisTimeoutException 派生自 TimeoutException，
        // 不能把真正的 Redis 超时误当成"等待超时"吞掉。
        try
        {
            await signal.WaitAsync(delay, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }
    }

    private static TagList CreateTags(string name) => new() { { "queue", name }, { "payload_type", typeof(T).Name } };

    private static RedisKey GetItemsKey(string name) => $"{keyPrefix}items:{name}";

    private static RedisKey GetReceiptKey(string name, RedisValue id) => $"{keyPrefix}receipt:{name.Length}:{name}:{id}";

    private static long GetLeaseMilliseconds(TimeSpan leaseDuration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
        return (long)Math.Ceiling(leaseDuration.TotalMilliseconds);
    }

    private static string ResolveQueueName(string? queueName) => queueName is null ? DefaultQueueName :
        !string.IsNullOrWhiteSpace(queueName) ? queueName : throw new ArgumentException("Queue name must not be blank.", nameof(queueName));

    private static string CreateKeyPrefix()
    {
        string typeHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(GetTypeIdentity(typeof(T)))));
        return $"{{ProductLower}}:queue:{{{typeHash}}}:";
    }

    private static string GetTypeIdentity(Type type)
    {
        if (type.HasElementType)
        {
            return $"{type.Name}:{GetTypeIdentity(type.GetElementType()!)}";
        }

        Type definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        string identity = $"{definition.FullName},{definition.Assembly.GetName().Name}";
        return type.IsGenericType ? $"{identity}<{string.Join(';', type.GetGenericArguments().Select(GetTypeIdentity))}>" : identity;
    }

    private IDatabase GetStartedDatabase()
    {
        int state = Volatile.Read(ref this._state);
        ObjectDisposedException.ThrowIf(state == Disposed, this);
        if (state != Started)
        {
            throw new InvalidOperationException("The Redis queue provider must be started before use.");
        }

        return connection.GetDatabase(options.Value.Database);
    }

    private void EnsureServerVersion()
    {
        foreach (IServer server in connection.GetServers())
        {
            if (server.IsConnected && !server.IsReplica && server.Version < minimumServerVersion)
            {
                throw new NotSupportedException(
                    $"Redis {minimumServerVersion} or later is required for Streams delivery, but {server.EndPoint} is running {server.Version}.");
            }
        }
    }

    private async Task<List<QueueDelivery<T>>> ReceiveAvailableAsync(string name, int limit, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase database = this.GetStartedDatabase();
        RedisKey itemsKey = GetItemsKey(name);
        try
        {
            try
            {
                await database.StreamCreateConsumerGroupAsync(itemsKey, ConsumerGroup, "0", createStream: true)
                    .WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (RedisServerException ex) when (ex.Message.StartsWith("BUSYGROUP", StringComparison.Ordinal))
            {
            }

            List<QueueDelivery<T>> deliveries = [];
            RedisValue start = "-";
            // 先恢复待确认消息；有效凭据代表仍有人处理，跳过它们并继续分页，不能阻塞后续过期消息。
            while (deliveries.Count < limit)
            {
                StreamPendingMessageInfo[] pending = await database.StreamPendingMessagesAsync(itemsKey, ConsumerGroup,
                    MaxReceiveBatch, ConsumerName, start, "+").WaitAsync(cancellationToken).ConfigureAwait(false);
                foreach (StreamPendingMessageInfo message in pending)
                {
                    QueueDelivery<T>? delivery = await this.TryReceivePendingAsync(name, message.MessageId,
                        leaseDuration, cancellationToken).ConfigureAwait(false);
                    if (delivery is not null)
                    {
                        deliveries.Add(delivery);
                        if (deliveries.Count == limit)
                        {
                            return deliveries;
                        }
                    }
                }

                if (pending.Length < MaxReceiveBatch)
                {
                    break;
                }

                start = $"({pending[^1].MessageId}";
            }

            // 新消息先进入 Redis 待确认列表，再登记凭据；中途退出仍可由上面的恢复流程重新领取。
            while (deliveries.Count < limit)
            {
                int count = Math.Min(limit - deliveries.Count, MaxReceiveBatch);
                StreamEntry[] entries = await database.StreamReadGroupAsync(itemsKey, ConsumerGroup, ConsumerName, ">", count)
                    .WaitAsync(cancellationToken).ConfigureAwait(false);
                foreach (StreamEntry entry in entries)
                {
                    QueueDelivery<T>? delivery = await this.TryReceivePendingAsync(name, entry.Id,
                        leaseDuration, cancellationToken).ConfigureAwait(false);
                    if (delivery is not null)
                    {
                        deliveries.Add(delivery);
                    }
                }

                if (entries.Length < count)
                {
                    break;
                }
            }

            return deliveries;
        }
        catch (Exception ex) when (ex is RedisException or InvalidOperationException)
        {
            logger.DeliveryFailed(ex, name, "Receive");
            throw;
        }
    }

    private async Task<QueueDelivery<T>?> TryReceivePendingAsync(string name, RedisValue id, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase database = this.GetStartedDatabase();
        RedisKey receiptKey = GetReceiptKey(name, id);
        // 预读只用于快速跳过有效租约；事务条件才保证两个消费者不能同时登记本次交付。
        if (await database.KeyExistsAsync(receiptKey).WaitAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        RedisKey itemsKey = GetItemsKey(name);
        DateTimeOffset expirationTime = await this.GetExpirationTimeAsync(itemsKey, leaseDuration, cancellationToken).ConfigureAwait(false);
        string receipt = $"{id}|{Convert.ToHexString(RandomNumberGenerator.GetBytes(32))}";
        ITransaction transaction = database.CreateTransaction();
        transaction.AddCondition(Condition.KeyNotExists(receiptKey));
        transaction.AddCondition(Condition.StreamLengthGreaterThan(itemsKey, 0));
        Task<StreamEntry[]> claimed = transaction.StreamClaimAsync(itemsKey, ConsumerGroup, ConsumerName, 0, [id]);
        // 先设置相对有效期，避免后续命令失败留下永久凭据；再统一到服务端计算的到期时间。
        Task<bool> registered = transaction.StringSetAsync(receiptKey, receipt, TimeSpan.FromMilliseconds(GetLeaseMilliseconds(leaseDuration)));
        Task<bool> expired = transaction.KeyExpireAsync(receiptKey, expirationTime.UtcDateTime);
        if (!await transaction.ExecuteAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        await Task.WhenAll(claimed, registered, expired).WaitAsync(cancellationToken).ConfigureAwait(false);
        StreamEntry[] entries = await claimed.ConfigureAwait(false);
        if (entries.Length == 0)
        {
            // 消息已不存在时只删除自己登记的凭据，不能误删另一轮交付的新凭据。
            await database.StringDeleteAsync(receiptKey, ValueCondition.Equal(receipt))
                .WaitAsync(cancellationToken).ConfigureAwait(false);

            return null;
        }

        return this.ReadDelivery(name, entries[0], receipt, expirationTime);
    }

    private async Task<DateTimeOffset> GetExpirationTimeAsync(RedisKey itemsKey, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
    {
        IDatabase database = this.GetStartedDatabase();
        System.Net.EndPoint endpoint = await database.IdentifyEndpointAsync(itemsKey).WaitAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The Redis queue server could not be identified.");
        // 以消息所在 Redis 节点的时间计算租约，避免应用副本的时钟差异改变所有权期限。
        DateTime serverTime = await connection.GetServer(endpoint).TimeAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        return new DateTimeOffset(DateTime.SpecifyKind(serverTime, DateTimeKind.Utc)).AddMilliseconds(GetLeaseMilliseconds(leaseDuration));
    }

    private async Task<IReadOnlyCollection<string>> ChangeDeliveriesAsync(IReadOnlyCollection<string> receipts, TimeSpan? leaseDuration, string? queueName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();
        _ = this.GetStartedDatabase();
        string[] snapshot = [.. receipts];
        HashSet<string> uniqueReceipts = [with(StringComparer.Ordinal)];
        // 在第一条修改前检查整个批次，重复凭据不能重复续期或产生含糊的批量结果。
        foreach (string receipt in snapshot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(receipt);
            if (!uniqueReceipts.Add(receipt))
            {
                throw new ArgumentException("Receipts must not contain duplicates.", nameof(receipts));
            }
        }

        List<string> successes = [];
        foreach (string receipt in snapshot)
        {
            if (await this.ChangeDeliveryAsync(name, receipt, leaseDuration, null, RedisValue.Null, cancellationToken).ConfigureAwait(false))
            {
                successes.Add(receipt);
            }
        }

        return successes;
    }

    private async Task<bool> ChangeDeliveryAsync(string name, string receipt, TimeSpan? leaseDuration, string? target, RedisValue payload, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase database = this.GetStartedDatabase();
        string operation = target is not null ? "Transfer" : leaseDuration.HasValue ? "Renew" : "Complete";
        int separator = receipt.IndexOf('|');
        if (separator <= 0)
        {
            logger.DeliveryRejected(name, operation, "Invalid receipt format");
            return false;
        }

        RedisValue id = receipt[..separator];
        RedisKey receiptKey = GetReceiptKey(name, id);
        RedisKey itemsKey = GetItemsKey(name);
        try
        {
            if (await database.StringGetAsync(receiptKey).WaitAsync(cancellationToken).ConfigureAwait(false) != receipt)
            {
                logger.DeliveryRejected(name, operation, "Receipt expired or replaced");
                return false;
            }

            StreamPendingMessageInfo[] pending = await database.StreamPendingMessagesAsync(itemsKey, ConsumerGroup, 1,
                ConsumerName, id, id).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (pending.Length == 0)
            {
                // 查询期间可能已被别人完成；凭据也失效则正常拒绝，凭据仍有效才是状态不一致。
                if (await database.StringGetAsync(receiptKey).WaitAsync(cancellationToken).ConfigureAwait(false) != receipt)
                {
                    logger.DeliveryRejected(name, operation, "Receipt expired or replaced");
                    return false;
                }

                throw new InvalidOperationException("The pending queue delivery is missing.");
            }

            DateTimeOffset? expirationTime = leaseDuration is TimeSpan duration
                ? await this.GetExpirationTimeAsync(itemsKey, duration, cancellationToken).ConfigureAwait(false) : null;
            ITransaction transaction = database.CreateTransaction();
            // 预读后租约仍可能到期或被重领，必须在提交时再次匹配原凭据，禁止恢复旧所有权。
            transaction.AddCondition(Condition.StringEqual(receiptKey, receipt));
            transaction.AddCondition(Condition.StreamLengthGreaterThan(itemsKey, 0));
            if (expirationTime is DateTimeOffset expiration)
            {
                Task<bool> renewed = transaction.KeyExpireAsync(receiptKey, expiration.UtcDateTime);
                bool success = await transaction.ExecuteAsync().WaitAsync(cancellationToken).ConfigureAwait(false)
                    && await renewed.WaitAsync(cancellationToken).ConfigureAwait(false);
                if (success)
                {
                    logger.DeliverySucceeded(name, operation, null);
                }
                else
                {
                    logger.DeliveryRejected(name, operation, "Lease or stream condition no longer holds");
                }

                return success;
            }

            Task<RedisValue>? appended = null;
            if (target is not null)
            {
                RedisKey targetKey = GetItemsKey(target);
                // 错误类型应抛出故障而非伪装成凭据失效；事务条件另外防止预读后的类型变化。
                _ = await database.StreamLengthAsync(targetKey).WaitAsync(cancellationToken).ConfigureAwait(false);
                transaction.AddCondition(Condition.StreamLengthGreaterThan(targetKey, -1));
                appended = transaction.StreamAddAsync(targetKey, "payload", payload);
            }

            // 转移目标写入与源确认、删除、凭据清理必须一起提交，不能先结束源交付再投递目标。
            Task<long> acknowledged = transaction.StreamAcknowledgeAsync(itemsKey, ConsumerGroup, id);
            Task<long> deleted = transaction.StreamDeleteAsync(itemsKey, [id]);
            Task<bool> removed = transaction.KeyDeleteAsync(receiptKey);
            if (!await transaction.ExecuteAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
            {
                logger.DeliveryRejected(name, operation, "Lease or stream condition no longer holds");
                return false;
            }

            List<Task> commands = [acknowledged, deleted, removed];
            if (appended is not null)
            {
                commands.Add(appended);
            }

            // Redis 事务执行期错误不会自动回滚；检查每条命令结果后才能报告完成，异常不代表未提交。
            await Task.WhenAll(commands).WaitAsync(cancellationToken).ConfigureAwait(false);
            if (await acknowledged.ConfigureAwait(false) != 1 || await deleted.ConfigureAwait(false) != 1 || !await removed.ConfigureAwait(false))
            {
                throw new InvalidOperationException("The queue delivery was not fully completed.");
            }

            logger.DeliverySucceeded(name, operation, target);
            return true;
        }
        catch (Exception ex) when (ex is RedisException or InvalidOperationException)
        {
            logger.DeliveryFailed(ex, name, operation);
            throw;
        }
    }

    private QueueDelivery<T> ReadDelivery(string name, StreamEntry entry, string receipt, DateTimeOffset expirationTime)
    {
        byte[]? payload = (byte[]?)entry.Values.FirstOrDefault(field => field.Name == "payload").Value;
        try
        {
            T item = payload is null ? throw new JsonException("The queue payload is missing.") :
                JsonSerializer.Deserialize<T>(payload) ?? throw new JsonException("The payload deserialized to null.");
            return new QueueDelivery<T>
            {
                Item = item,
                Receipt = receipt,
                LeaseExpirationTime = expirationTime
            };
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            logger.PoisonMessage(ex, name, typeof(T).Name, payload?.LongLength ?? 0);
            RedisQueueTelemetry.Poisoned.Add(1, CreateTags(name));
            throw;
        }
    }

    private void Notify(string name)
    {
        this.Wake(name);
        try
        {
            connection.GetSubscriber().Publish(signalChannel, name, CommandFlags.FireAndForget);
        }
        catch (RedisException ex)
        {
            logger.SignalFailed(ex, name);
        }
    }

    private void OnSignal(RedisChannel channel, RedisValue message)
    {
        this.Wake(message.IsNull ? null : (string?)message);
    }

    /// <summary>
    /// 唤醒等待指定队列的消费者；<paramref name="name"/> 为 null 时唤醒全部。
    /// </summary>
    private void Wake(string? name)
    {
        foreach (KeyValuePair<TaskCompletionSource, string> waiter in this._waiters)
        {
            if (name is null || waiter.Value == name)
            {
                waiter.Key.TrySetResult();
            }
        }
    }

    private async Task UnsubscribeAsync()
    {
        if (this._handler is null)
        {
            return;
        }

        try
        {
            await connection.GetSubscriber().UnsubscribeAsync(signalChannel, this._handler).ConfigureAwait(false);
        }
        catch (RedisException ex)
        {
            logger.UnsubscribeFailed(ex, typeof(T).Name);
        }
    }
}
