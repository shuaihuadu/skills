// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Queue.Redis;

/// <summary>
/// 基于 Redis List 的队列提供程序（至多一次投递）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>键布局：</strong>键前缀由 <typeparamref name="T"/> 的类型标识哈希生成；队列操作只访问单个键。
/// </para>
/// <list type="bullet">
/// <item><description><c>items:{队列名}</c>：消息列表（List）。</description></item>
/// <item><description><c>dead:{队列名}</c>：死信列表，保存无法反序列化的消息（最多保留 1000 条）。</description></item>
/// <item><description><c>signal</c>：Pub/Sub 频道，入队后通知阻塞中的消费者。</description></item>
/// </list>
/// <para>
/// <strong>Redis 版本：</strong>批量出队使用 <c>LPOP key count</c>，需要 Redis 6.2+，启动时会检查。
/// </para>
/// <para>
/// <strong>投递语义：</strong>消息被 LPOP 之后只存在于消费者内存中，消费者崩溃会丢失消息（至多一次）。
/// 需要至少一次投递时，应改用 LMOVE + processing 列表或 Redis Streams。
/// </para>
/// <para>
/// <strong>阻塞出队：</strong>不使用 BLPOP（会阻塞共享的连接复用器）。入队后发布 Pub/Sub 通知唤醒消费者，
/// 另有 1 秒间隔的兜底轮询，以处理通知丢失或未发布的情况。
/// </para>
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

    // 单次 Redis 往返处理的最大条数，避免长时间占用 Redis 单线程。
    private const int EnqueueChunkSize = 1000;
    private const int MaxPopBatch = 1000;

    // 死信列表保留的最大条数，超出后丢弃最旧的。
    private const int DeadLetterLimit = 1000;

    // LPOP key count 需要 Redis 6.2+。
    private static readonly Version minimumServerVersion = new(6, 2);

    private static readonly TimeSpan defaultWait = TimeSpan.FromSeconds(30);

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
    /// <remarks>
    /// 等待期间被取消时返回 default（而不是抛出异常）。
    /// <paramref name="timeout"/> 为 <see cref="Timeout.InfiniteTimeSpan"/> 表示一直等待。
    /// </remarks>
    public async Task<T?> BlockingDequeueAsync(string? queueName = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        TimeSpan wait = timeout ?? defaultWait;
        bool infinite = wait == Timeout.InfiniteTimeSpan;
        if (!infinite)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(wait, TimeSpan.Zero, nameof(timeout));
        }

        string name = ResolveQueueName(queueName);
        long start = Stopwatch.GetTimestamp();
        while (!cancellationToken.IsCancellationRequested)
        {
            // 必须在检查队列之前登记等待者，否则"检查之后、等待之前"到达的通知会丢失。
            TaskCompletionSource waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
            this._waiters[waiter] = name;
            try
            {
                (bool found, T? item) = await this.TryPopAsync(name).ConfigureAwait(false);
                if (found)
                {
                    return item;
                }

                TimeSpan delay = fallbackPoll;
                if (!infinite)
                {
                    TimeSpan remaining = wait - Stopwatch.GetElapsedTime(start);
                    if (remaining <= TimeSpan.Zero)
                    {
                        return default;
                    }

                    if (remaining < delay)
                    {
                        delay = remaining;
                    }
                }

                await WaitForSignalAsync(waiter.Task, delay, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                this._waiters.TryRemove(waiter, out _);
            }
        }

        return default;
    }

    /// <inheritdoc />
    public async Task ClearAsync(string? queueName = null, CancellationToken cancellationToken = default)
    {
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase database = this.GetStartedDatabase();
        try
        {
            await database.KeyDeleteAsync(GetItemsKey(name)).ConfigureAwait(false);
        }
        catch (RedisException ex)
        {
            logger.ClearFailed(ex, name);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<T?> DequeueAsync(string? queueName = null, CancellationToken cancellationToken = default)
    {
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();
        (_, T? item) = await this.TryPopAsync(name).ConfigureAwait(false);
        return item;
    }

    /// <inheritdoc />
    /// <remarks>
    /// 无法反序列化的消息会被送入死信列表，不计入返回结果。队列中的消息不足时只返回实际数量。
    /// </remarks>
    public async Task<IReadOnlyCollection<T>> DequeueBatchAsync(int maxBatchSize, string? queueName = null, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBatchSize);
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();

        // 循环内刻意不再检查取消令牌：消息一旦被弹出就只存在于内存中，
        // 因为取消而放弃已弹出的消息会造成丢失。
        List<T> results = [];
        while (results.Count < maxBatchSize)
        {
            int request = Math.Min(maxBatchSize - results.Count, MaxPopBatch);
            RedisValue[] items = await this.PopBatchAsync(name, request).ConfigureAwait(false);
            List<RedisValue>? poison = null;
            foreach (RedisValue raw in items)
            {
                if (this.TryDeserialize(name, raw, out T? value))
                {
                    results.Add(value!);
                }
                else
                {
                    (poison ??= []).Add(raw);
                }
            }

            if (poison is not null)
            {
                await this.DeadLetterAsync(name, [.. poison]).ConfigureAwait(false);
            }

            if (items.Length < request)
            {
                break; // 队列已取空
            }
        }

        if (results.Count > 0)
        {
            RedisQueueTelemetry.Dequeued.Add(results.Count, CreateTags(name));
            logger.Dequeued(name, results.Count);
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
            // null 会被序列化成 JSON "null"，出队时无法区分为有效消息，所以在入队时就拒绝。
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
                RedisValue[] chunk = payloads.GetRange(offset, Math.Min(EnqueueChunkSize, payloads.Count - offset)).ToArray();
                await database.ListRightPushAsync(itemsKey, chunk).ConfigureAwait(false);
            }
        }
        catch (RedisException ex)
        {
            logger.EnqueueFailed(ex, name, payloads.Count);
            throw;
        }

        RedisQueueTelemetry.Enqueued.Add(payloads.Count, CreateTags(name));
        logger.Enqueued(name, payloads.Count);

        // 先直接唤醒本进程内的消费者，再通过 Pub/Sub 通知其他进程。
        // 通知是 fire-and-forget：丢失时消费者会在下一次兜底轮询时发现消息。
        this.Wake(name);
        _ = connection.GetSubscriber().PublishAsync(signalChannel, name, CommandFlags.FireAndForget);
    }

    /// <inheritdoc />
    public int GetQueueCount(string? queueName = null)
    {
        long length = this.GetStartedDatabase().ListLength(GetItemsKey(ResolveQueueName(queueName)));

        // 超过 int.MaxValue 时返回上限，而不是抛出 OverflowException。
        return length > int.MaxValue ? int.MaxValue : (int)length;
    }

    /// <inheritdoc />
    public async Task<T?> PeekAsync(string? queueName = null, CancellationToken cancellationToken = default)
    {
        string name = ResolveQueueName(queueName);
        cancellationToken.ThrowIfCancellationRequested();
        RedisValue raw = await this.GetStartedDatabase().ListGetByIndexAsync(GetItemsKey(name), 0).ConfigureAwait(false);
        if (raw.IsNull)
        {
            return default;
        }

        // 毒消息在这里只会被记录日志；真正出队时才会被移入死信列表。
        return this.TryDeserialize(name, raw, out T? value) ? value : default;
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
            catch (RedisException ex)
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

    /// <inheritdoc />
    public bool TryDequeue(out T? item, string? queueName = null)
    {
        string name = ResolveQueueName(queueName);
        IDatabase database = this.GetStartedDatabase();
        RedisKey key = GetItemsKey(name);
        while (true)
        {
            RedisValue raw;
            try
            {
                raw = database.ListLeftPop(key);
            }
            catch (RedisException ex)
            {
                logger.DequeueFailed(ex, name);
                throw;
            }

            if (raw.IsNull)
            {
                item = default;
                return false;
            }

            if (this.TryDeserialize(name, raw, out item))
            {
                RedisQueueTelemetry.Dequeued.Add(1, CreateTags(name));
                return true;
            }

            // 毒消息：送入死信列表后继续取下一条，避免非空队列看起来像空队列。
            this.DeadLetter(name, raw);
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static TagList CreateTags(string name) => new() { { "queue", name }, { "payload_type", typeof(T).Name } };

    private static RedisKey GetItemsKey(string name) => $"{keyPrefix}items:{name}";

    private static RedisKey GetDeadLetterKey(string name) => $"{keyPrefix}dead:{name}";

    private static string ResolveQueueName(string? queueName) => queueName is null ? DefaultQueueName :
        !string.IsNullOrWhiteSpace(queueName) ? queueName : throw new ArgumentException("Queue name must not be blank.", nameof(queueName));

    // 不要修改：它决定了 Redis key，修改后已有队列里的数据将无法读取。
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
                    $"Redis {minimumServerVersion} or later is required (LPOP with count), but {server.EndPoint} is running {server.Version}.");
            }
        }
    }

    private async Task<RedisValue[]> PopBatchAsync(string name, int count)
    {
        IDatabase database = this.GetStartedDatabase();
        try
        {
            // 注意：这里刻意不传取消令牌。命令一旦发出，服务端就可能已经弹出了消息，
            // 此时放弃等待响应会导致消息丢失。
            // key 不存在时 StackExchange.Redis 可能返回 null，而返回类型没有标注为可空，这里做防御处理。
            RedisValue[]? popped = await database.ListLeftPopAsync(GetItemsKey(name), count).ConfigureAwait(false);
            return popped ?? [];
        }
        catch (RedisException ex)
        {
            logger.DequeueFailed(ex, name);
            throw;
        }
    }

    /// <summary>
    /// 弹出一条可反序列化的消息；毒消息会被送入死信列表并跳过，
    /// 这样一条坏消息不会让非空队列看起来像空队列。
    /// </summary>
    private async Task<(bool Found, T? Item)> TryPopAsync(string name)
    {
        RedisKey key = GetItemsKey(name);
        while (true)
        {
            IDatabase database = this.GetStartedDatabase();
            RedisValue raw;
            try
            {
                raw = await database.ListLeftPopAsync(key).ConfigureAwait(false);
            }
            catch (RedisException ex)
            {
                logger.DequeueFailed(ex, name);
                throw;
            }

            if (raw.IsNull)
            {
                return (false, default);
            }

            if (this.TryDeserialize(name, raw, out T? value))
            {
                RedisQueueTelemetry.Dequeued.Add(1, CreateTags(name));
                logger.Dequeued(name, 1);
                return (true, value);
            }

            await this.DeadLetterAsync(name, [raw]).ConfigureAwait(false);
        }
    }

    private bool TryDeserialize(string name, RedisValue raw, out T? value)
    {
        try
        {
            // JSON "null" 反序列化出来是 null，不是有效消息，同样按毒消息处理。
            value = JsonSerializer.Deserialize<T>((byte[])raw!) ?? throw new JsonException("The payload deserialized to null.");
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidCastException)
        {
            // 绝不记录消息内容本身：其中可能包含 prompt、个人信息等敏感数据，只记录大小。
            logger.PoisonMessage(ex, name, typeof(T).Name, raw.Length());
            RedisQueueTelemetry.Poisoned.Add(1, CreateTags(name));
            value = default;
            return false;
        }
    }

    private async Task DeadLetterAsync(string name, RedisValue[] payloads)
    {
        try
        {
            IDatabase database = connection.GetDatabase(options.Value.Database);
            RedisKey key = GetDeadLetterKey(name);

            // 事务：追加并裁剪长度，保证死信列表不会无限增长。
            ITransaction transaction = database.CreateTransaction();
            Task<long> push = transaction.ListRightPushAsync(key, payloads);
            Task trim = transaction.ListTrimAsync(key, -DeadLetterLimit, -1);
            await transaction.ExecuteAsync().ConfigureAwait(false);
            await Task.WhenAll(push, trim).ConfigureAwait(false);
            RedisQueueTelemetry.DeadLettered.Add(payloads.Length, CreateTags(name));
        }
        catch (RedisException ex)
        {
            // 不能因为毒消息让消费者崩溃，但这是真实的数据丢失，必须醒目地记录。
            logger.DeadLetterFailed(ex, name, payloads.Length);
        }
    }

    // 同步版本，供 TryDequeue 使用。
    private void DeadLetter(string name, RedisValue payload)
    {
        try
        {
            IDatabase database = connection.GetDatabase(options.Value.Database);
            RedisKey key = GetDeadLetterKey(name);
            ITransaction transaction = database.CreateTransaction();
            Task<long> push = transaction.ListRightPushAsync(key, payload);
            Task trim = transaction.ListTrimAsync(key, -DeadLetterLimit, -1);
            transaction.Execute();
            Task.WaitAll(push, trim);
            RedisQueueTelemetry.DeadLettered.Add(1, CreateTags(name));
        }
        catch (RedisException ex)
        {
            logger.DeadLetterFailed(ex, name, 1);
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
