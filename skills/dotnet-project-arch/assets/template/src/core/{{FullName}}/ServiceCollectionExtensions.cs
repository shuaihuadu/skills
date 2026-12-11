// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供创建 {{ProductDisplayName}} 服务构建器的扩展方法。
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 为指定服务集合和应用配置创建 {{ProductDisplayName}} 服务构建器。
    /// </summary>
    /// <param name="services">用于注册 {{ProductDisplayName}} 服务的集合。</param>
    /// <param name="configuration">用于读取模块设置的应用配置。</param>
    /// <returns>用于链式配置 {{ProductDisplayName}} 的构建器。</returns>
    public static {{Product}}Builder Add{{Product}}(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Add{{Product}}Services(configuration);

        return new {{Product}}Builder(services, configuration);
    }

    private static IServiceCollection Add{{Product}}Services(this IServiceCollection services, IConfiguration configuration)
    {
        // 在此处注册核心业务服务。
        _ = configuration;
// {{#IF_SAMPLE}}
        services.AddScoped<ISampleService, SampleService>();
// {{#ENDIF_SAMPLE}}
        return services;
    }
}
