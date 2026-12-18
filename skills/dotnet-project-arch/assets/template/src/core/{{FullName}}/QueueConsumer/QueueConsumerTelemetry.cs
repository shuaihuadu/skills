// Copyright (c) {{Company}}. All rights reserved.

using System.Diagnostics.Metrics;
using Microsoft.Extensions.Logging;

namespace {{FullName}};

/// <summary>
/// 封装队列消费的标准低基数指标。
/// </summary>
public sealed class QueueConsumerTelemetry : IDisposable
{
    /// <summary>
    /// Meter 名称。
    /// </summary>
    public const string MeterName = "{{FullName}}.QueueConsumer";
    private readonly Meter meter = new(MeterName);
    private readonly Counter<long> queueProcessedCounter;
    private readonly Counter<long> queueFailedCounter;
    private readonly Counter<long> queueDeadLetterCounter;

    /// <summary>
    /// 初始化 <see cref="QueueConsumerTelemetry"/> 实例。
    /// </summary>
    /// <param name="logger">日志记录器。</param>
    public QueueConsumerTelemetry(ILogger<QueueConsumerTelemetry> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        this.queueProcessedCounter = this.meter.CreateCounter<long>(
            "{{ProductLower}}_queue_processed_total",
            unit: "{message}",
            description: "Total async queue messages processed by the worker.");
        this.queueFailedCounter = this.meter.CreateCounter<long>(
            "{{ProductLower}}_queue_failed_total",
            unit: "{message}",
            description: "Total async queue messages that failed and were scheduled for retry.");
        this.queueDeadLetterCounter = this.meter.CreateCounter<long>(
            "{{ProductLower}}_queue_deadletter_total",
            unit: "{message}",
            description: "Total async queue messages moved to the dead-letter queue.");
    }

    /// <summary>
    /// 记录队列消费成功计数。
    /// </summary>
    /// <param name="messageType">消息类型。</param>
    /// <param name="count">成功条数。</param>
    public void RecordQueueProcessed(QueueMessageType messageType, long count = 1) =>
        this.queueProcessedCounter.Add(count, new KeyValuePair<string, object?>("message_type", messageType.ToString()));

    /// <summary>
    /// 记录队列消费失败进入重试的计数。
    /// </summary>
    /// <param name="messageType">消息类型。</param>
    /// <param name="count">失败条数。</param>
    public void RecordQueueFailed(QueueMessageType messageType, long count = 1) =>
        this.queueFailedCounter.Add(count, new KeyValuePair<string, object?>("message_type", messageType.ToString()));

    /// <summary>
    /// 记录转入死信队列的计数。
    /// </summary>
    /// <param name="messageType">消息类型。</param>
    /// <param name="count">死信条数。</param>
    public void RecordQueueDeadLetter(QueueMessageType messageType, long count = 1) =>
        this.queueDeadLetterCounter.Add(count, new KeyValuePair<string, object?>("message_type", messageType.ToString()));

    /// <inheritdoc />
    public void Dispose()
    {
        this.meter.Dispose();
    }
}
