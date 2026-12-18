namespace {{FullName}}.WebApi;

/// <summary>
/// 管理当前 API 进程的消息生产者连接，不领取或处理消息。
/// </summary>
/// <param name="queueProvider">生产者使用的队列实例。</param>
public sealed class QueueProviderHostedService(IQueueProvider<QueueMessage> queueProvider) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken = default) => queueProvider.StartAsync(cancellationToken);

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken = default) => queueProvider.StopAsync(cancellationToken);
}
