// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义一次批量领取消息的数量与时间限制。
/// </summary>
public sealed record QueueReceiveRequest
{
    /// <summary>
    /// 获取单次最多领取的消息数量，必须大于零。
    /// </summary>
    public required int MaxBatchSize { get; init; }

    /// <summary>
    /// 获取每条消息从领取时起计算的租约时长，必须大于零。
    /// </summary>
    public required TimeSpan LeaseDuration { get; init; }

    /// <summary>
    /// 获取没有可领取消息时的最长等待时长；零表示不等待，负值不允许。
    /// </summary>
    public TimeSpan WaitTimeout { get; init; }
}
