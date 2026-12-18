// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示通用队列消费者服务的运行状态。
/// </summary>
public enum QueueConsumerStatus
{
    /// <summary>
    /// 已停止。
    /// </summary>
    Stopped = 0,

    /// <summary>
    /// 启动中。
    /// </summary>
    Starting = 1,

    /// <summary>
    /// 运行中。
    /// </summary>
    Running = 2,

    /// <summary>
    /// 停止排空中。
    /// </summary>
    Stopping = 3,

    /// <summary>
    /// 故障状态（等待宿主重启恢复）。
    /// </summary>
    Faulted = 4,
}
