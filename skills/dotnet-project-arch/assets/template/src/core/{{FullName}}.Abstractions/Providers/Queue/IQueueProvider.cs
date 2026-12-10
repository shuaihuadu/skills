// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义队列的生命周期及消息读写操作。
/// </summary>
/// <typeparam name="T">队列项的类型。</typeparam>
public interface IQueueProvider<T>
{
    /// <summary>
    /// 完成提供程序处理队列操作所需的准备工作。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示启动操作的任务。</returns>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 停止队列提供程序并执行必要的资源清理。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示停止操作的任务。</returns>
    Task StopAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 将单个项目加入队列。
    /// </summary>
    /// <param name="item">要入队的项目。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示入队操作的任务。</returns>
    Task EnqueueAsync(T item, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 将多个项目加入同一队列。
    /// </summary>
    /// <param name="items">要入队的项目集合。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示批量入队操作的任务。</returns>
    Task EnqueueBatchAsync(IEnumerable<T> items, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 从队列移除并返回一个项目；队列为空时不等待新项目。
    /// </summary>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示出队操作的任务；队列为空时，结果为类型 <typeparamref name="T" /> 的默认值。</returns>
    Task<T?> DequeueAsync(string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 同步尝试从队列移除一个项目；队列为空时不等待新项目。
    /// </summary>
    /// <param name="item">成功时为取出的项目；否则为类型 <typeparamref name="T" /> 的默认值。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <returns>成功取出项目时为 <see langword="true" />；否则为 <see langword="false" />。</returns>
    bool TryDequeue(out T? item, string? queueName = null);

    /// <summary>
    /// 等待队列中有项目可出队，直到取到项目、超时或取消。
    /// </summary>
    /// <remarks>
    /// 与 <see cref="DequeueAsync" /> 不同，此方法在队列为空时等待新项目。
    /// 不支持阻塞式出队的提供程序可通过轮询实现等待，并应响应取消请求。
    /// </remarks>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="timeout">最长等待时间；为 <see langword="null" /> 时使用提供程序的默认超时时间。</param>
    /// <param name="cancellationToken">用于提前结束等待的取消令牌。</param>
    /// <returns>表示出队操作的任务；超时或取消时，结果为类型 <typeparamref name="T" /> 的默认值。</returns>
    Task<T?> BlockingDequeueAsync(string? queueName = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 从队列移除并返回不超过指定数量的项目。
    /// </summary>
    /// <param name="maxBatchSize">单次最多取出的项目数量。</param>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示批量出队操作的任务，结果为取出的项目集合。</returns>
    Task<IReadOnlyCollection<T>> DequeueBatchAsync(int maxBatchSize, string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 查看队首项目但不将其移除。
    /// </summary>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示查看操作的任务；队列为空时，结果为类型 <typeparamref name="T" /> 的默认值。</returns>
    Task<T?> PeekAsync(string? queueName = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取队列当前的项目数量。
    /// </summary>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <returns>队列中的项目数量。</returns>
    int GetQueueCount(string? queueName = null);

    /// <summary>
    /// 移除指定队列中的所有项目。
    /// </summary>
    /// <param name="queueName">队列名称；为 <see langword="null" /> 时使用默认队列。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>表示清空操作的任务。</returns>
    Task ClearAsync(string? queueName = null, CancellationToken cancellationToken = default);
}
