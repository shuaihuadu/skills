// Copyright (c) {{Company}}. All rights reserved.

using {{FullName}};

namespace {{FullName}}.QueueConsumer.Worker;

/// <summary>
/// 通用异步队列消费 Worker 托管外壳：负责启动、心跳巡检、故障自动恢复与优雅停机。
/// </summary>
public sealed class QueueConsumerWorker(
    IQueueConsumerService queueConsumerService,
    ILogger<QueueConsumerWorker> logger) : BackgroundService
{
    private static readonly TimeSpan heartbeatInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan statusLogInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan restartBackoff = TimeSpan.FromSeconds(5);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("{{ProductDisplayName}} QueueConsumerWorker starting.");

        try
        {
            await queueConsumerService.StartAsync(stoppingToken).ConfigureAwait(false);
            DateTimeOffset lastStatusLogTime = DateTimeOffset.UtcNow;

            using PeriodicTimer timer = new(heartbeatInterval);
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                QueueConsumerStatus status = queueConsumerService.GetStatus();
                DateTimeOffset now = DateTimeOffset.UtcNow;

                if (now - lastStatusLogTime >= statusLogInterval)
                {
                    logger.LogInformation("{{ProductDisplayName}} QueueConsumerWorker status: {Status}", status);
                    lastStatusLogTime = now;
                }

                if (status == QueueConsumerStatus.Faulted)
                {
                    logger.LogWarning("QueueConsumerService is Faulted; attempting automatic restart.");
                    await queueConsumerService.StopAsync(stoppingToken).ConfigureAwait(false);
                    await Task.Delay(restartBackoff, stoppingToken).ConfigureAwait(false);
                    await queueConsumerService.StartAsync(stoppingToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("{{ProductDisplayName}} QueueConsumerWorker stopping.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{{ProductDisplayName}} QueueConsumerWorker terminated with unhandled exception.");
            throw;
        }
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("{{ProductDisplayName}} QueueConsumerWorker draining in-flight queue batches.");
        try
        {
            await queueConsumerService.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await base.StopAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
