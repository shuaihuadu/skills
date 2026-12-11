// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Cache.Redis;

/// <summary>
/// 定义 Redis 缓存的连接配置。
/// </summary>
public sealed class RedisCacheOptions
{
    /// <summary>
    /// Redis 缓存配置节名称，同时作为缓存连接的依赖注入键。
    /// </summary>
    public const string ConfigurationSectionName = "{{Product}}:Cache:Redis";

    /// <summary>
    /// 获取或设置 Redis 连接字符串。
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置 Redis 数据库编号；-1 使用连接的默认数据库。
    /// </summary>
    public int Database { get; set; } = -1;
}
