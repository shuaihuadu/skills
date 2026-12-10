// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Queue.Redis;

/// <summary>
/// Redis 队列提供程序的连接配置。
/// </summary>
public class RedisQueueOptions
{
    /// <summary>
    /// Redis 队列选项的配置节路径。
    /// </summary>
    public const string ConfigurationSectionName = "{{Product}}:Queue:Redis";

    /// <summary>
    /// 获取或设置 Redis 连接字符串。
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置 Redis 数据库编号；<c>-1</c> 表示使用连接的默认数据库。
    /// </summary>
    public int Database { get; set; } = -1;
}
