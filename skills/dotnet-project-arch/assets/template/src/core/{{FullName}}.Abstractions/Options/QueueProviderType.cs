// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 队列配置中可指定的提供程序类型。
/// </summary>
public enum QueueProviderType
{
    /// <summary>
    /// 选择默认队列提供程序，当前为 Redis。
    /// </summary>
    Default = 0,

    /// <summary>
    /// 显式选择 Redis 队列提供程序。
    /// </summary>
    Redis = 1,
}
