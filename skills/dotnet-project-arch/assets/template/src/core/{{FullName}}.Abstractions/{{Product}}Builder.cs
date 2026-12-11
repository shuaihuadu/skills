// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 保存宿主服务集合和应用配置，供 {{ProductDisplayName}} 模块链式注册使用。
/// </summary>
public sealed class {{Product}}Builder
{
    /// <summary>
    /// 获取 DI 服务集合
    /// </summary>
    public IServiceCollection Services { get; }

    /// <summary>
    /// 获取应用配置
    /// </summary>
    public IConfiguration Configuration { get; }

    /// <summary>
    /// 初始化 <see cref="{{Product}}Builder"/> 实例
    /// </summary>
    /// <param name="services">DI 服务集合</param>
    /// <param name="configuration">应用配置</param>
    internal {{Product}}Builder(IServiceCollection services, IConfiguration configuration)
    {
        this.Services = services;
        this.Configuration = configuration;
    }
}
