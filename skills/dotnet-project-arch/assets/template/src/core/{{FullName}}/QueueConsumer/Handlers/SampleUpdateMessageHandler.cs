namespace {{FullName}};

/// <summary>按消息调用业务服务，并仅返回处理失败的消息。</summary>
/// <param name="sampleService">作用域内的示例业务服务。</param>
/// <param name="logger">日志记录器。</param>
public sealed class SampleUpdateMessageHandler(ISampleService sampleService, ILogger<SampleUpdateMessageHandler> logger) : IQueueMessageHandler
{
    /// <inheritdoc />
    public QueueMessageType MessageType => QueueMessageType.SampleUpdate;

    /// <inheritdoc />
    public async Task<IReadOnlyList<QueueMessage>> HandleBatchAsync(IReadOnlyList<QueueMessage> messages, CancellationToken cancellationToken = default)
    {
        List<QueueMessage> failed = [];
        foreach (QueueMessage message in messages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                SampleUpdateMessage payload = JsonSerializer.Deserialize<SampleUpdateMessage>(message.PayloadJson)
                    ?? throw new JsonException("Sample update payload is null.");
                await sampleService.UpdateAsync(payload.Id, payload.Request, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Sample update failed. MessageId={MessageId}", message.Id);
                failed.Add(message);
            }
        }
        return failed;
    }
}
