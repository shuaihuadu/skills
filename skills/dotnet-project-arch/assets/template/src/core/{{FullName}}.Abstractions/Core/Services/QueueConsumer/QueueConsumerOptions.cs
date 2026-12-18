// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示通用异步队列消费 Worker 的运行选项。
/// </summary>
public sealed class QueueConsumerOptions
{
    /// <summary>
    /// 配置节路径。
    /// </summary>
    public const string ConfigurationSectionName = "{{Product}}:QueueConsumer";

    /// <summary>
    /// 应用任务队列名称。
    /// </summary>
    public const string ApplicationQueue = "application-tasks";

    /// <summary>
    /// 死信队列名称。
    /// </summary>
    public const string DefaultDeadLetterQueue = "dead-letter";

    /// <summary>
    /// 获取或设置监听的队列名称列表。
    /// </summary>
    public string[] QueueNames { get; set; } = [ApplicationQueue];

    /// <summary>
    /// 获取或设置死信队列名称。
    /// </summary>
    public string DeadLetterQueueName { get; set; } = DefaultDeadLetterQueue;

    /// <summary>
    /// 获取或设置全局最大并发处理批次数。
    /// </summary>
    public int MaxConcurrentProcessing { get; set; } = 8;

    /// <summary>
    /// 获取或设置单次批量出队最大条数。
    /// </summary>
    public int MaxBatchSize { get; set; } = 100;

    /// <summary>
    /// 获取或设置单条消息最大重试次数。
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// 获取或设置指数退避基础间隔。
    /// </summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// 获取或设置所有队列为空时的等待间隔。
    /// </summary>
    public TimeSpan EmptyQueueDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// 获取或设置消费循环异常后的等待间隔。
    /// </summary>
    public TimeSpan ErrorDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 获取或设置启动缓冲延迟。
    /// </summary>
    public TimeSpan StartupDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// 获取或设置停机时等待在途任务与重试入队完成的宽限期。
    /// </summary>
    public TimeSpan ShutdownDrainTimeout { get; set; } = TimeSpan.FromSeconds(15);
}
