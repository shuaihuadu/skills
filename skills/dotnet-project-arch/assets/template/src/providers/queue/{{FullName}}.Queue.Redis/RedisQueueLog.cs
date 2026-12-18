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
    /// 提供程序启动失败，包括不支持的 Redis 版本。
    /// </summary>
    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Redis queue provider for {PayloadType} failed to start.")]
    public static partial void StartFailed(this ILogger logger, Exception exception, string payloadType);

    /// <summary>
    /// 取消订阅信号频道失败；消息发现仍有轮询兜底。
    /// </summary>
    [LoggerMessage(EventId = 4, Level = LogLevel.Warning, Message = "Failed to unsubscribe the Redis queue signal channel for {PayloadType}; consumers fall back to polling.")]
    public static partial void UnsubscribeFailed(this ILogger logger, Exception exception, string payloadType);

    /// <summary>
    /// 入队失败；批量入队时可能已有部分分块写入。
    /// </summary>
    [LoggerMessage(EventId = 10, Level = LogLevel.Error, Message = "Failed to enqueue {Count} message(s) to queue '{QueueName}'. The batch may have been partially written.")]
    public static partial void EnqueueFailed(this ILogger logger, Exception exception, string queueName, int count);

    /// <summary>
    /// 交付操作失败，已提交的结果可能未知。
    /// </summary>
    [LoggerMessage(EventId = 11, Level = LogLevel.Error, Message = "Redis {Operation} failed for queue '{QueueName}'; committed results may be unknown.")]
    public static partial void DeliveryFailed(this ILogger logger, Exception exception, string queueName, string operation);

    /// <summary>
    /// 通知发送失败，由轮询发现消息。
    /// </summary>
    [LoggerMessage(EventId = 12, Level = LogLevel.Warning, Message = "Failed to signal queue '{QueueName}'; consumers fall back to polling.")]
    public static partial void SignalFailed(this ILogger logger, Exception exception, string queueName);

    /// <summary>
    /// 入队成功（Debug 级别，热路径）。
    /// </summary>
    [LoggerMessage(EventId = 13, Level = LogLevel.Debug, Message = "Enqueued {Count} message(s) to queue '{QueueName}'.")]
    public static partial void Enqueued(this ILogger logger, string queueName, int count);

    /// <summary>
    /// 领取成功（Debug 级别，热路径）。
    /// </summary>
    [LoggerMessage(EventId = 14, Level = LogLevel.Debug, Message = "Received {Count} message(s) from queue '{QueueName}'.")]
    public static partial void Received(this ILogger logger, string queueName, int count);

    /// <summary>
    /// 交付修改已提交；目标队列仅在转移时有值。
    /// </summary>
    [LoggerMessage(EventId = 15, Level = LogLevel.Debug, Message = "Redis {Operation} committed for queue '{QueueName}' (target '{TargetQueueName}').")]
    public static partial void DeliverySucceeded(this ILogger logger, string queueName, string operation, string? targetQueueName);

    /// <summary>
    /// 交付凭据失效或条件竞争失败，本次未提交修改。
    /// </summary>
    [LoggerMessage(EventId = 16, Level = LogLevel.Debug, Message = "Redis {Operation} was not committed for queue '{QueueName}': {Reason}.")]
    public static partial void DeliveryRejected(this ILogger logger, string queueName, string operation, string reason);

    /// <summary>
    /// 消息无法反序列化，保留待确认状态。
    /// </summary>
    [LoggerMessage(EventId = 20, Level = LogLevel.Error, Message = "Message in queue '{QueueName}' could not be deserialized as {PayloadType} ({Size} bytes); retaining the pending message.")]
    public static partial void PoisonMessage(this ILogger logger, Exception exception, string queueName, string payloadType, long size);
}
