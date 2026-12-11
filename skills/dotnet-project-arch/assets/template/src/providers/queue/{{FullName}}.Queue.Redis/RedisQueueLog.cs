// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Queue.Redis;

/// <summary>
/// 通过 <c>LoggerMessage</c> 源生成器生成的日志方法。
/// </summary>
/// <remarks>
/// 放在非泛型类中，因为源生成器不支持泛型的包含类型。
/// 日志中只记录队列名、数量和大小，绝不记录消息内容（其中可能包含 prompt、个人信息等敏感数据）。
/// 日志模板保持英文，便于在日志平台中检索和聚合。
/// </remarks>
internal static partial class RedisQueueLog
{
    /// <summary>
    /// 提供程序启动成功。
    /// </summary>
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Redis queue provider for {PayloadType} started (database {Database}).")]
    public static partial void Started(this ILogger logger, string payloadType, int database);

    /// <summary>
    /// 提供程序已停止。
    /// </summary>
    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Redis queue provider for {PayloadType} stopped.")]
    public static partial void Stopped(this ILogger logger, string payloadType);

    /// <summary>
    /// 提供程序启动失败（Ping 或订阅失败）。
    /// </summary>
    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Redis queue provider for {PayloadType} failed to start.")]
    public static partial void StartFailed(this ILogger logger, Exception exception, string payloadType);

    /// <summary>
    /// 取消订阅信号频道失败；阻塞出队会退化为轮询，不影响功能。
    /// </summary>
    [LoggerMessage(EventId = 4, Level = LogLevel.Warning, Message = "Failed to unsubscribe the Redis queue signal channel for {PayloadType}; consumers fall back to polling.")]
    public static partial void UnsubscribeFailed(this ILogger logger, Exception exception, string payloadType);

    /// <summary>
    /// 入队失败；批量入队时可能已有部分分块写入。
    /// </summary>
    [LoggerMessage(EventId = 10, Level = LogLevel.Error, Message = "Failed to enqueue {Count} message(s) to queue '{QueueName}'. The batch may have been partially written.")]
    public static partial void EnqueueFailed(this ILogger logger, Exception exception, string queueName, int count);

    /// <summary>
    /// 出队失败。
    /// </summary>
    [LoggerMessage(EventId = 11, Level = LogLevel.Error, Message = "Failed to dequeue from queue '{QueueName}'.")]
    public static partial void DequeueFailed(this ILogger logger, Exception exception, string queueName);

    /// <summary>
    /// 清空队列失败。
    /// </summary>
    [LoggerMessage(EventId = 12, Level = LogLevel.Error, Message = "Failed to clear queue '{QueueName}'.")]
    public static partial void ClearFailed(this ILogger logger, Exception exception, string queueName);

    /// <summary>
    /// 入队成功（Debug 级别，热路径）。
    /// </summary>
    [LoggerMessage(EventId = 13, Level = LogLevel.Debug, Message = "Enqueued {Count} message(s) to queue '{QueueName}'.")]
    public static partial void Enqueued(this ILogger logger, string queueName, int count);

    /// <summary>
    /// 出队成功（Debug 级别，热路径）。
    /// </summary>
    [LoggerMessage(EventId = 14, Level = LogLevel.Debug, Message = "Dequeued {Count} message(s) from queue '{QueueName}'.")]
    public static partial void Dequeued(this ILogger logger, string queueName, int count);

    /// <summary>
    /// 消息无法反序列化（毒消息），将被移入死信列表。
    /// </summary>
    [LoggerMessage(EventId = 20, Level = LogLevel.Error, Message = "Message in queue '{QueueName}' could not be deserialized as {PayloadType} ({Size} bytes); moving it to the dead-letter list.")]
    public static partial void PoisonMessage(this ILogger logger, Exception exception, string queueName, string payloadType, long size);

    /// <summary>
    /// 毒消息移入死信列表失败，这些消息已经丢失。
    /// </summary>
    [LoggerMessage(EventId = 21, Level = LogLevel.Critical, Message = "Failed to move {Count} poison message(s) from queue '{QueueName}' to the dead-letter list; the message(s) are lost.")]
    public static partial void DeadLetterFailed(this ILogger logger, Exception exception, string queueName, int count);
}
