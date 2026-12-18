// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义一条交付转入目标队列时所需的凭据和消息内容。
/// </summary>
/// <typeparam name="T">队列项的类型。</typeparam>
public sealed record QueueTransfer<T>
{
    /// <summary>
    /// 获取源交付的非空凭据；须原样使用领取结果中的凭据。
    /// </summary>
    public required string Receipt { get; init; }

    /// <summary>
    /// 获取目标队列名称，必须非空；允许使用源队列名称进行重新排队。
    /// </summary>
    public required string TargetQueueName { get; init; }

    /// <summary>
    /// 获取投递到目标队列的消息，可包含业务层更新后的重试信息。
    /// </summary>
    public required T Item { get; init; }
}
