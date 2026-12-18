// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义通用异步队列消费者服务契约。
/// </summary>
public interface IQueueConsumerService
{
    /// <summary>
    /// 启动队列消费循环。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示启动完成的任务。</returns>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 优雅停止队列消费循环，并在宽限期内等待在途任务与重试投递完成。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示停止完成的任务。</returns>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取消费者当前运行状态。
    /// </summary>
    /// <returns>消费者状态。</returns>
    QueueConsumerStatus GetStatus();
}
