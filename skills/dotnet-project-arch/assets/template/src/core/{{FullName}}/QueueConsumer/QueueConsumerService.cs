// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 通用异步队列消费者服务：领取后处理并确认，支持租约续期、原子重试与死信转移及优雅排空停机。
/// </summary>
public sealed class QueueConsumerService(
    IServiceScopeFactory scopeFactory,
    IQueueProvider<QueueMessage> queueProvider,
    IOptions<QueueConsumerOptions> options,
    ILogger<QueueConsumerService> logger,
    QueueConsumerTelemetry telemetry) : IQueueConsumerService, IAsyncDisposable
{
    private const int ConsecutiveErrorThreshold = 10;
    // 每次领取保留两分钟处理权，每三十秒续期；续期失败或结果未知时停止处理，不能继续确认消息。
    private static readonly TimeSpan deliveryLeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan renewalInterval = TimeSpan.FromSeconds(30);

    private readonly QueueConsumerOptions _consumerOptions = options.Value;
    private readonly Lock _statusLock = new();
    private readonly SemaphoreSlim _processingSemaphore = new(
        Math.Max(1, options.Value.MaxConcurrentProcessing),
        Math.Max(1, options.Value.MaxConcurrentProcessing));
    private readonly ConcurrentDictionary<long, Task> _activeTasks = new();

    private QueueConsumerStatus _status = QueueConsumerStatus.Stopped;
    private CancellationTokenSource? _pollCts;
    private Task? _pollLoopTask;
    private long _taskSequence;
    private int _disposed;

    /// <inheritdoc />
    public QueueConsumerStatus GetStatus()
    {
        // 读取当前运行状态；与启动、停机共用状态锁，避免读到并发修改中的状态。
        lock (this._statusLock)
        {
            return this._status;
        }
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        // 仅在已停止或故障状态下启动队列实现和后台领取循环；重复启动不执行，启动异常则置为故障并向调用方抛出。
        lock (this._statusLock)
        {
            if (this._status is not (QueueConsumerStatus.Stopped or QueueConsumerStatus.Faulted))
            {
                logger.LogWarning("QueueConsumerService is already active. CurrentStatus={Status}", this._status);
                return;
            }

            this._status = QueueConsumerStatus.Starting;
        }

        try
        {
            await queueProvider.StartAsync(cancellationToken).ConfigureAwait(false);

            this._pollCts?.Dispose();
            this._pollCts = new CancellationTokenSource();
            CancellationToken pollToken = this._pollCts.Token;

            this._pollLoopTask = Task.Run(() => this.RunPollLoopAsync(pollToken), CancellationToken.None);

            lock (this._statusLock)
            {
                this._status = QueueConsumerStatus.Running;
            }

            logger.LogInformation(
                "QueueConsumerService started. Queues={Queues}, MaxConcurrency={MaxConcurrency}, MaxBatchSize={MaxBatchSize}",
                string.Join(',', this._consumerOptions.QueueNames),
                this._consumerOptions.MaxConcurrentProcessing,
                this._consumerOptions.MaxBatchSize);
        }
        catch (Exception ex)
        {
            lock (this._statusLock)
            {
                this._status = QueueConsumerStatus.Faulted;
            }

            logger.LogError(ex, "QueueConsumerService failed to start.");
            throw;
        }
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        // 停止领取新消息，等待已领取批次结束，再停止队列实现；超时、取消或停止失败时记录原因并置为故障，不向外重抛。
        lock (this._statusLock)
        {
            if (this._status is not (QueueConsumerStatus.Running or QueueConsumerStatus.Faulted))
            {
                return;
            }

            this._status = QueueConsumerStatus.Stopping;
        }

        logger.LogInformation("QueueConsumerService stopping; draining in-flight batches.");

        string stopStage = "StopPolling";
        try
        {
            // 先停止领取，再等待已领取批次处理和确认；正常停机不取消这些批次的处理权续期。
            if (this._pollCts is not null)
            {
                await this._pollCts.CancelAsync().ConfigureAwait(false);
            }

            if (this._pollLoopTask is not null)
            {
                await this._pollLoopTask.WaitAsync(this._consumerOptions.ShutdownDrainTimeout, cancellationToken).ConfigureAwait(false);
            }

            Task[] running = [.. this._activeTasks.Values];
            stopStage = "DrainBatches";
            if (running.Length > 0)
            {
                using CancellationTokenSource drainCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                drainCts.CancelAfter(this._consumerOptions.ShutdownDrainTimeout);
                await Task.WhenAll(running).WaitAsync(drainCts.Token).ConfigureAwait(false);
            }

            stopStage = "StopProvider";
            await queueProvider.StopAsync(cancellationToken).ConfigureAwait(false);

            lock (this._statusLock)
            {
                this._status = QueueConsumerStatus.Stopped;
            }

            logger.LogInformation("QueueConsumerService stopped cleanly.");
        }
        catch (Exception ex)
        {
            lock (this._statusLock)
            {
                this._status = QueueConsumerStatus.Faulted;
            }

            if (ex is OperationCanceledException && cancellationToken.IsCancellationRequested)
            {
                logger.LogInformation("QueueConsumerService stop cancelled by caller. Stage={Stage}", stopStage);
            }
            else if ((ex is TimeoutException && stopStage != "StopProvider") || (ex is OperationCanceledException && stopStage == "DrainBatches"))
            {
                logger.LogWarning("QueueConsumerService stop timed out. Stage={Stage}, DrainTimeoutSeconds={DrainTimeoutSeconds}, ActiveBatchCount={ActiveBatchCount}",
                    stopStage, this._consumerOptions.ShutdownDrainTimeout.TotalSeconds, this._activeTasks.Count);
            }
            else
            {
                logger.LogWarning(ex, "QueueConsumerService failed to stop. Stage={Stage}", stopStage);
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // 只执行一次清理：先尝试停机，再释放领取循环的取消源和批次并发控制资源。
        if (Interlocked.Exchange(ref this._disposed, 1) != 0)
        {
            return;
        }

        await this.StopAsync(CancellationToken.None).ConfigureAwait(false);
        this._pollCts?.Dispose();
        this._processingSemaphore.Dispose();
    }

    /// <summary>
    /// 轮流从配置的队列领取消息，在并发名额内登记并启动批次处理任务。
    /// </summary>
    /// <remarks>
    /// <para>启动时先等待配置的延迟；一轮没有消息时等待后再领取，取消时退出，不取消已启动的批次。</para>
    /// <para>领取异常后延迟重试；连续十次异常则置为故障并退出，完整走完一轮后清零连续异常次数。</para>
    /// </remarks>
    /// <param name="cancellationToken">停止领取循环的取消令牌，不用于取消已领取批次。</param>
    /// <returns>表示领取循环运行至退出的任务。</returns>
    private async Task RunPollLoopAsync(CancellationToken cancellationToken = default)
    {
        if (this._consumerOptions.StartupDelay > TimeSpan.Zero)
        {
            try
            {
                await Task.Delay(this._consumerOptions.StartupDelay, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }

        int consecutiveErrors = 0;
        int batchLimit = Math.Clamp(this._consumerOptions.MaxBatchSize, 1, 500);

        while (!cancellationToken.IsCancellationRequested)
        {
            string? currentQueueName = null;
            try
            {
                bool processedAny = false;

                foreach (string queueName in this._consumerOptions.QueueNames)
                {
                    currentQueueName = queueName;
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    await this._processingSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
                    IReadOnlyCollection<QueueDelivery<QueueMessage>> deliveries;
                    try
                    {
                        deliveries = await queueProvider
                            .ReceiveBatchAsync(new QueueReceiveRequest
                            {
                                MaxBatchSize = batchLimit,
                                LeaseDuration = deliveryLeaseDuration,
                                WaitTimeout = TimeSpan.Zero,
                            }, queueName, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch
                    {
                        this._processingSemaphore.Release();
                        throw;
                    }

                    if (deliveries.Count == 0)
                    {
                        this._processingSemaphore.Release();
                        continue;
                    }

                    processedAny = true;
                    logger.LogDebug("Queue deliveries received. QueueName={QueueName}, Count={Count}, LeaseSeconds={LeaseSeconds}",
                        queueName, deliveries.Count, deliveryLeaseDuration.TotalSeconds);
                    long taskId = Interlocked.Increment(ref this._taskSequence);
                    TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    // 先登记再执行，即使处理同步完成，排空时也不会留下已完成任务。
                    this._activeTasks[taskId] = completion.Task;
                    _ = this.RunBatchTaskAsync(taskId, queueName, deliveries, completion);
                }

                currentQueueName = null;
                consecutiveErrors = 0;

                if (!processedAny)
                {
                    await Task.Delay(this._consumerOptions.EmptyQueueDelay, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                consecutiveErrors++;
                logger.LogError(ex, "QueueConsumerService poll loop error. QueueName={QueueName}, ConsecutiveErrors={Count}", currentQueueName, consecutiveErrors);

                if (consecutiveErrors >= ConsecutiveErrorThreshold)
                {
                    lock (this._statusLock)
                    {
                        this._status = QueueConsumerStatus.Faulted;
                    }

                    logger.LogCritical("QueueConsumerService transitioned to Faulted after {Count} consecutive errors.", consecutiveErrors);
                    return;
                }

                try
                {
                    await Task.Delay(this._consumerOptions.ErrorDelay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// 管理一个已登记批次的处理和续期，结束后释放并发名额并通知停机等待方。
    /// </summary>
    /// <remarks>
    /// <para>处理期间并行续期；处理结束或中止后停止续期、移除在途登记，并完成等待信号。</para>
    /// <para>处理权丢失导致的取消不重复报错；其他异常记录未确认结果，不擅自确认或补投剩余消息。</para>
    /// </remarks>
    /// <param name="taskId">本批次的在途任务登记标识。</param>
    /// <param name="queueName">领取消息的源队列名称。</param>
    /// <param name="deliveries">本次领取的消息及其交付凭据。</param>
    /// <param name="completion">批次清理结束后完成的信号，供停机排空等待。</param>
    /// <returns>表示批次处理及清理的任务。</returns>
    private async Task RunBatchTaskAsync(
        long taskId,
        string queueName,
        IReadOnlyCollection<QueueDelivery<QueueMessage>> deliveries,
        TaskCompletionSource completion)
    {
        using DeliveryBatch batch = new(deliveries);
        using CancellationTokenSource renewalCancellation = new();
        Task renewalTask = this.RenewDeliveriesAsync(queueName, batch, renewalCancellation.Token);
        try
        {
            await this.ProcessBatchAsync(queueName, batch, batch.ProcessingCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (batch.ProcessingCancellation.IsCancellationRequested)
        {
            // 续期或确认路径已经记录中止原因；不把同一次处理权丢失再记成批次故障。
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Queue batch stopped; remaining delivery outcomes are unconfirmed. QueueName={QueueName}, PendingCount={PendingCount}", queueName, batch.Pending.Count);
        }
        finally
        {
            await renewalCancellation.CancelAsync().ConfigureAwait(false);
            await renewalTask.ConfigureAwait(false);
            this._processingSemaphore.Release();
            this._activeTasks.TryRemove(taskId, out _);
            completion.TrySetResult();
        }
    }

    /// <summary>
    /// 为尚未确认或转移的消息延长处理权，防止处理期间被其他消费者重新领取。
    /// </summary>
    /// <remarks>
    /// <para>启动后立即续期，此后每三十秒续期一次，每次延长两分钟；没有待结束交付时退出。</para>
    /// <para>与确认、转移共用协调锁；任一凭据续期失败或续期结果未知时取消整个批次，停止后续处理和结束交付。</para>
    /// </remarks>
    /// <param name="queueName">消息所在的源队列名称。</param>
    /// <param name="batch">保存待结束交付、协调锁和处理取消源的批次。</param>
    /// <param name="cancellationToken">批次结束时停止续期循环的取消令牌。</param>
    /// <returns>表示续期循环运行至退出的任务。</returns>
    private async Task RenewDeliveriesAsync(string queueName, DeliveryBatch batch, CancellationToken cancellationToken = default)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await batch.Coordination.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    string[] receipts = [.. batch.Pending.Keys];
                    if (receipts.Length == 0)
                    {
                        return;
                    }

                    IReadOnlyCollection<string> renewed = await queueProvider
                        .RenewBatchAsync(receipts, deliveryLeaseDuration, queueName, cancellationToken).ConfigureAwait(false);
                    HashSet<string> renewedReceipts = [.. renewed];
                    int renewedCount = receipts.Count(renewedReceipts.Contains);
                    if (receipts.Any(receipt => !renewedReceipts.Contains(receipt)))
                    {
                        // 必须全部续期成功；部分成功也停止整个批次，未确认消息留给后续重新领取。
                        logger.LogWarning("Queue delivery ownership lost; cancelling batch. QueueName={QueueName}, RequestedCount={RequestedCount}, RenewedCount={RenewedCount}",
                            queueName, receipts.Length, renewedCount);
                        await batch.ProcessingCancellation.CancelAsync().ConfigureAwait(false);
                        return;
                    }
                    logger.LogDebug("Queue deliveries renewed. QueueName={QueueName}, Count={Count}, LeaseSeconds={LeaseSeconds}",
                        queueName, renewedCount, deliveryLeaseDuration.TotalSeconds);
                }
                finally
                {
                    batch.Coordination.Release();
                }

                await Task.Delay(renewalInterval, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Queue renewal outcome unknown; cancelling batch. QueueName={QueueName}", queueName);
            await batch.ProcessingCancellation.CancelAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 按消息类型调用业务处理器，处理完成后确认成功消息，并为失败消息安排重试或死信转移。
    /// </summary>
    /// <remarks>
    /// <para>已过业务有效期的消息直接结束交付，不调用处理器；没有对应处理器的消息直接转入死信队列。</para>
    /// <para>每个类型分组使用两分钟的处理取消时限；处理异常或超时按整组失败处理，正常返回时只重试处理器报告的失败消息。</para>
    /// <para>批次失去处理权时中止，不再确认或转移消息；各组按顺序处理，成功消息先确认，失败消息再安排转移。</para>
    /// </remarks>
    /// <param name="queueName">领取消息的源队列名称。</param>
    /// <param name="batch">本次领取且尚未结束交付的批次。</param>
    /// <param name="cancellationToken">处理权丢失或结束交付失败时取消后续操作的令牌。</param>
    /// <returns>表示业务处理及交付结果处理的任务。</returns>
    private async Task ProcessBatchAsync(string queueName, DeliveryBatch batch, CancellationToken cancellationToken = default)
    {
        QueueDelivery<QueueMessage>[] deliveries = [.. batch.Pending.Values];
        DateTimeOffset now = DateTimeOffset.UtcNow;
        // 业务有效期与领取租约不同：已过业务有效期的消息只结束交付，不调用处理器。
        QueueDelivery<QueueMessage>[] expired = [.. deliveries.Where(delivery => delivery.Item.ExpirationTime < now)];
        if (expired.Length > 0)
        {
            logger.LogWarning("Ending expired queue messages. QueueName={QueueName}, Count={Count}", queueName, expired.Length);
            await this.SettleDeliveriesAsync(queueName, batch, expired, null, cancellationToken).ConfigureAwait(false);
        }

        QueueDelivery<QueueMessage>[] valid = [.. deliveries.Where(delivery => !delivery.Item.ExpirationTime.HasValue || delivery.Item.ExpirationTime >= now)];
        if (valid.Length == 0)
        {
            return;
        }

        using IServiceScope scope = scopeFactory.CreateScope();
        Dictionary<QueueMessageType, IQueueMessageHandler> handlers = scope.ServiceProvider
            .GetServices<IQueueMessageHandler>()
            .ToDictionary(handler => handler.MessageType);

        foreach (IGrouping<QueueMessageType, QueueDelivery<QueueMessage>> group in valid.GroupBy(delivery => delivery.Item.MessageType))
        {
            cancellationToken.ThrowIfCancellationRequested();
            QueueDelivery<QueueMessage>[] groupDeliveries = [.. group];
            List<QueueMessage> items = [.. groupDeliveries.Select(delivery => delivery.Item)];
            if (!handlers.TryGetValue(group.Key, out IQueueMessageHandler? handler))
            {
                logger.LogWarning("No IQueueMessageHandler registered; planning dead-letter transfer. QueueName={QueueName}, MessageType={MessageType}, TargetQueueName={TargetQueueName}, Count={Count}",
                    queueName, group.Key, this._consumerOptions.DeadLetterQueueName, items.Count);
                QueueTransfer<QueueMessage>[] transfers = [.. groupDeliveries.Select(delivery => new QueueTransfer<QueueMessage>
                {
                    Receipt = delivery.Receipt,
                    TargetQueueName = this._consumerOptions.DeadLetterQueueName,
                    Item = delivery.Item with { LastError = $"No handler registered for {group.Key}." },
                })];
                await this.SettleDeliveriesAsync(queueName, batch, groupDeliveries, transfers, cancellationToken).ConfigureAwait(false);
                continue;
            }

            IReadOnlyList<QueueMessage> failed;
            string? failureReason = null;
            // 每组处理最多两分钟；停机只停止领取，失去处理权则立即取消，处理超时按本组失败重试。
            using CancellationTokenSource batchCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            batchCts.CancelAfter(deliveryLeaseDuration);
            try
            {
                failed = await handler.HandleBatchAsync(items, batchCts.Token).ConfigureAwait(false);
                if (failed.Any(message => !items.Any(item => string.Equals(item.Id, message.Id, StringComparison.Ordinal))))
                {
                    throw new InvalidOperationException("Handler returned messages outside the delivered batch.");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // 已失去处理权，不再将消息判为业务失败，也不确认或转移源消息。
                throw;
            }
            catch (OperationCanceledException) when (batchCts.IsCancellationRequested)
            {
                logger.LogWarning("Queue handler timed out. QueueName={QueueName}, MessageType={MessageType}, Count={Count}, TimeoutSeconds={TimeoutSeconds}",
                    queueName, group.Key, items.Count, deliveryLeaseDuration.TotalSeconds);
                failed = items;
                failureReason = "Handler processing timed out.";
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Queue handler failed. QueueName={QueueName}, MessageType={MessageType}, Count={Count}", queueName, group.Key, items.Count);
                failed = items;
                failureReason = ex.Message;
            }

            cancellationToken.ThrowIfCancellationRequested();
            HashSet<string> failedIds = [.. failed.Select(message => message.Id)];
            QueueDelivery<QueueMessage>[] succeeded = [.. groupDeliveries.Where(delivery => !failedIds.Contains(delivery.Item.Id))];
            logger.LogDebug("Queue handler returned. QueueName={QueueName}, MessageType={MessageType}, SucceededCount={SucceededCount}, FailedCount={FailedCount}",
                queueName, group.Key, succeeded.Length, groupDeliveries.Length - succeeded.Length);
            if (succeeded.Length > 0)
            {
                await this.SettleDeliveriesAsync(queueName, batch, succeeded, null, cancellationToken).ConfigureAwait(false);
            }

            if (failed.Count > 0)
            {
                QueueDelivery<QueueMessage>[] failedDeliveries = [.. groupDeliveries.Where(delivery => failedIds.Contains(delivery.Item.Id))];
                await this.HandleFailuresAsync(queueName, batch, failedDeliveries, failureReason, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// 为失败消息增加尝试次数，等待重试间隔后原子转回源队列或转入死信队列。
    /// </summary>
    /// <remarks>
    /// <para>增加后的次数不超过重试上限（含上限）时转回源队列，超过上限时转入死信队列。</para>
    /// <para>同批按仍可重试消息中的最大次数计算指数退避，最多等待三十秒；等待期间保留源交付并继续续期，取消时不再转移。</para>
    /// </remarks>
    /// <param name="queueName">失败消息的源队列，也是重试的目标队列。</param>
    /// <param name="batch">负责续期和协调结束交付的批次。</param>
    /// <param name="failedDeliveries">需要重试或转入死信的失败交付。</param>
    /// <param name="reason">本次失败原因，可为 null；未提供时保留消息已有原因，没有已有原因则使用默认说明。</param>
    /// <param name="cancellationToken">取消退避等待及后续转移的令牌。</param>
    /// <returns>表示失败消息转移处理的任务。</returns>
    private async Task HandleFailuresAsync(
        string queueName,
        DeliveryBatch batch,
        IReadOnlyList<QueueDelivery<QueueMessage>> failedDeliveries,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        List<QueueTransfer<QueueMessage>> transfers = [];
        int maxRetryAttempt = 0;

        // 失败后次数加一：不超过上限（含上限）转回源队列，超过上限转入死信；两者都用原子转移结束源交付。
        foreach (QueueDelivery<QueueMessage> delivery in failedDeliveries)
        {
            QueueMessage message = delivery.Item;
            int nextAttempt = message.AttemptCount + 1;
            QueueMessage updated = message with
            {
                AttemptCount = nextAttempt,
                LastError = reason ?? message.LastError ?? "Handler reported failure.",
            };

            if (nextAttempt <= this._consumerOptions.MaxRetryAttempts)
            {
                maxRetryAttempt = Math.Max(maxRetryAttempt, nextAttempt);
                telemetry.RecordQueueFailed(message.MessageType);
            }
            transfers.Add(new QueueTransfer<QueueMessage>
            {
                Receipt = delivery.Receipt,
                TargetQueueName = nextAttempt <= this._consumerOptions.MaxRetryAttempts ? queueName : this._consumerOptions.DeadLetterQueueName,
                Item = updated,
            });
        }

        TimeSpan delay = TimeSpan.Zero;
        if (maxRetryAttempt > 0)
        {
            double factor = Math.Pow(2, Math.Max(0, maxRetryAttempt - 1));
            delay = TimeSpan.FromMilliseconds(Math.Min(30_000, this._consumerOptions.RetryBaseDelay.TotalMilliseconds * factor));
        }

        foreach (IGrouping<(string TargetQueueName, int AttemptCount), QueueTransfer<QueueMessage>> transferGroup in transfers.GroupBy(transfer => (transfer.TargetQueueName, transfer.Item.AttemptCount)))
        {
            logger.LogWarning("Queue failure transfer planned. QueueName={QueueName}, TargetQueueName={TargetQueueName}, AttemptCount={AttemptCount}, MaxRetryAttempts={MaxRetryAttempts}, Count={Count}, DelayMilliseconds={DelayMilliseconds}",
                queueName, transferGroup.Key.TargetQueueName, transferGroup.Key.AttemptCount, this._consumerOptions.MaxRetryAttempts, transferGroup.Count(), delay.TotalMilliseconds);
        }

        // 同批采用最大重试次数的指数退避，最多三十秒；等待期间继续续期，失去处理权则取消等待和转移。
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }

        await this.SettleDeliveriesAsync(queueName, batch, failedDeliveries, transfers, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 向队列确认消息已完成，或原子转移到重试、死信队列，并移除明确成功的交付凭据。
    /// </summary>
    /// <remarks>
    /// <para>未提供转移项时执行完成确认，提供转移项时执行原子转移；两者都与续期串行，仅按队列返回的成功凭据更新批次及指标。</para>
    /// <para>部分成功时保留未成功凭据并取消后续处理；调用异常时结果可能已经提交，同样中止批次，不用普通入队补投。</para>
    /// </remarks>
    /// <param name="queueName">需要结束交付的源队列名称。</param>
    /// <param name="batch">保存待结束凭据及协调锁的批次。</param>
    /// <param name="deliveries">本次要确认或转移的交付。</param>
    /// <param name="transfers">包含目标队列及消息内容的转移项，可为 null；为 null 时只确认完成。</param>
    /// <param name="cancellationToken">取消等待协调锁及队列调用的令牌。</param>
    /// <returns>表示完成确认或原子转移的任务。</returns>
    private async Task SettleDeliveriesAsync(
        string queueName,
        DeliveryBatch batch,
        IReadOnlyCollection<QueueDelivery<QueueMessage>> deliveries,
        IReadOnlyCollection<QueueTransfer<QueueMessage>>? transfers,
        CancellationToken cancellationToken = default)
    {
        await batch.Coordination.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[] receipts = [.. deliveries.Select(delivery => delivery.Receipt)];
            // 与续期串行，成功结束的凭据不再续期；异常不改投目标，避免重复投递。
            IReadOnlyCollection<string> settled = transfers is null
                ? await queueProvider.CompleteBatchAsync(receipts, queueName, cancellationToken).ConfigureAwait(false)
                : await queueProvider.TransferBatchAsync(transfers, queueName, cancellationToken).ConfigureAwait(false);
            HashSet<string> settledReceipts = [.. settled];
            foreach (QueueDelivery<QueueMessage> delivery in deliveries)
            {
                if (!settledReceipts.Contains(delivery.Receipt))
                {
                    continue;
                }

                batch.Pending.Remove(delivery.Receipt);
                if (transfers is null)
                {
                    if (!delivery.Item.ExpirationTime.HasValue || delivery.Item.ExpirationTime >= DateTimeOffset.UtcNow)
                    {
                        telemetry.RecordQueueProcessed(delivery.Item.MessageType, 1);
                    }
                }
                else if (transfers.Any(transfer => transfer.Receipt == delivery.Receipt && transfer.TargetQueueName == this._consumerOptions.DeadLetterQueueName))
                {
                    telemetry.RecordQueueDeadLetter(delivery.Item.MessageType, 1);
                }
            }

            int settledCount = receipts.Count(settledReceipts.Contains);
            string operation = transfers is null ? "Complete" : "Transfer";
            logger.LogDebug("Queue deliveries settled. QueueName={QueueName}, Operation={Operation}, RequestedCount={RequestedCount}, SettledCount={SettledCount}",
                queueName, operation, receipts.Length, settledCount);
            if (transfers is not null)
            {
                foreach (IGrouping<string, QueueTransfer<QueueMessage>> transferGroup in transfers.GroupBy(transfer => transfer.TargetQueueName))
                {
                    logger.LogDebug("Queue transfer result. QueueName={QueueName}, TargetQueueName={TargetQueueName}, RequestedCount={RequestedCount}, SettledCount={SettledCount}",
                        queueName, transferGroup.Key, transferGroup.Count(), transferGroup.Count(transfer => settledReceipts.Contains(transfer.Receipt)));
                }
            }
            if (receipts.Any(receipt => !settledReceipts.Contains(receipt)))
            {
                // 只移除明确成功的凭据；其余结果不能当成功，也不能改用普通入队补投。
                logger.LogWarning("Some queue deliveries were not settled; cancelling batch. QueueName={QueueName}, Operation={Operation}, RequestedCount={RequestedCount}, SettledCount={SettledCount}, UnsettledCount={UnsettledCount}",
                    queueName, operation, receipts.Length, settledCount, receipts.Length - settledCount);
                await batch.ProcessingCancellation.CancelAsync().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // 异常可能发生在提交之后；停止本批次后续操作，不推定源消息仍存在，也不向其他队列补投。
            logger.LogWarning(ex, "Queue delivery settlement outcome unknown; cancelling batch. QueueName={QueueName}, Operation={Operation}, RequestedCount={RequestedCount}, TargetQueueNames={TargetQueueNames}",
                queueName, transfers is null ? "Complete" : "Transfer", deliveries.Count,
                transfers is null ? null : string.Join(",", transfers.Select(transfer => transfer.TargetQueueName).Distinct(StringComparer.Ordinal)));
            await batch.ProcessingCancellation.CancelAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        finally
        {
            batch.Coordination.Release();
        }
    }

    // 只保存本次交付尚未明确结束的消息；协调锁防止续期与确认、转移同时操作同一批凭据。
    private sealed class DeliveryBatch(IReadOnlyCollection<QueueDelivery<QueueMessage>> deliveries) : IDisposable
    {
        public Dictionary<string, QueueDelivery<QueueMessage>> Pending { get; } = deliveries.ToDictionary(delivery => delivery.Receipt, StringComparer.Ordinal);

        public SemaphoreSlim Coordination { get; } = new(1, 1);

        public CancellationTokenSource ProcessingCancellation { get; } = new();

        /// <inheritdoc />
        public void Dispose()
        {
            // 批次任务及续期结束后释放处理取消源和协调锁；这里只清理本地资源，不确认或转移队列消息。
            this.ProcessingCancellation.Dispose();
            this.Coordination.Dispose();
        }
    }
}
