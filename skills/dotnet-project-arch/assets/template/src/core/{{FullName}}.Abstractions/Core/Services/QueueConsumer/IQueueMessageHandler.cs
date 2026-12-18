// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义按消息类型注册的批量队列消息处理器契约。
/// </summary>
public interface IQueueMessageHandler
{
    /// <summary>
    /// 获取该处理器负责的消息类型。
    /// </summary>
    QueueMessageType MessageType { get; }

    /// <summary>
    /// 批量处理一组同类型消息，并返回处理失败需要重试或转入死信的消息子集。
    /// </summary>
    /// <param name="messages">待处理的同类型消息批次。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>处理失败的消息列表；全部成功时返回空列表。</returns>
    Task<IReadOnlyList<QueueMessage>> HandleBatchAsync(
        IReadOnlyList<QueueMessage> messages,
        CancellationToken cancellationToken = default);
}
