namespace {{FullName}};

/// <summary>通过可靠队列投递示例更新，不在 API 请求内启动消费者。</summary>
/// <param name="sampleService">示例业务服务。</param>
/// <param name="queueProvider">已由宿主管理生命周期的生产者。</param>
public sealed class SampleQueueService(ISampleService sampleService, IQueueProvider<QueueMessage> queueProvider) : ISampleQueueService
{
    /// <inheritdoc />
    public async Task QueueUpdateAsync(string id, SampleUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        SampleResponse sample = await sampleService.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        QueueMessage message = new()
        {
            Id = Guid.NewBusinessId(),
            MessageType = QueueMessageType.SampleUpdate,
            PayloadJson = JsonSerializer.Serialize(new SampleUpdateMessage(sample.Id, request)),
            CreatedTime = DateTimeOffset.UtcNow,
        };
        await queueProvider.EnqueueAsync(message, QueueConsumerOptions.ApplicationQueue, cancellationToken).ConfigureAwait(false);
    }
}
