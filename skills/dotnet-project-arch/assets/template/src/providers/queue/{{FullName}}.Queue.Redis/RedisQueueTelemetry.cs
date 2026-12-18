// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Queue.Redis;

/// <summary>
/// 所有 <c>RedisQueueProvider&lt;T&gt;</c> 实例共用的指标定义。
/// </summary>
/// <remarks>
/// 接入 OpenTelemetry：<c>metrics.AddMeter(RedisQueueTelemetry.MeterName)</c>。
/// 标签：<c>queue</c>（队列名）和 <c>payload_type</c>（消息类型）。队列名应保持低基数，避免指标维度爆炸。
/// </remarks>
internal static class RedisQueueTelemetry
{
    /// <summary>
    /// Meter 名称。
    /// </summary>
    internal const string MeterName = "{{FullName}}.Queue.Redis";

    // 注意：meter 必须声明在使用它的指标之前（静态字段按文本顺序初始化）。
    private static readonly Meter meter = new(MeterName);

    /// <summary>
    /// 写入队列的消息数。
    /// </summary>
    internal static readonly Counter<long> Enqueued = meter.CreateCounter<long>(
        "{{ProductLower}}.queue.enqueued", unit: "{message}", description: "Messages written to a Redis queue.");

    /// <summary>
    /// 领取的消息数（包含重新交付，不含无法反序列化的消息）。
    /// </summary>
    internal static readonly Counter<long> Received = meter.CreateCounter<long>(
        "{{ProductLower}}.queue.received", unit: "{message}", description: "Messages received from a Redis stream, including redeliveries.");

    /// <summary>
    /// 无法反序列化的消息数。持续增长通常意味着生产者和消费者的消息结构不一致。
    /// </summary>
    internal static readonly Counter<long> Poisoned = meter.CreateCounter<long>(
        "{{ProductLower}}.queue.poisoned", unit: "{message}", description: "Messages that could not be deserialized.");

}
