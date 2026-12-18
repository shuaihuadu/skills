// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示通用异步队列中流转的标准消息包络。
/// </summary>
public sealed record QueueMessage
{
    /// <summary>
    /// 获取消息唯一标识。
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// 获取消息类型。
    /// </summary>
    public QueueMessageType MessageType { get; init; }

    /// <summary>
    /// 获取序列化后的 JSON 载荷。
    /// </summary>
    public required string PayloadJson { get; init; }

    /// <summary>
    /// 获取关联租户标识；平台范围消息为 <see langword="null"/>。
    /// </summary>
    public string? TenantId { get; init; }

    /// <summary>
    /// 获取消息创建时间（UTC）。
    /// </summary>
    public DateTimeOffset CreatedTime { get; init; }

    /// <summary>
    /// 获取可选的消息过期时间；超过该时间的消息将被跳过。
    /// </summary>
    public DateTimeOffset? ExpirationTime { get; init; }

    /// <summary>
    /// 获取已重试次数（首次投递为 0）。
    /// </summary>
    public int AttemptCount { get; init; }

    /// <summary>
    /// 获取最近一次失败的诊断摘要（不含敏感信息）。
    /// </summary>
    public string? LastError { get; init; }
}
