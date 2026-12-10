// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Queue.Redis;

/// <summary>
/// 提供 Redis 队列服务的依赖注入注册方法。
/// </summary>
internal static class ServiceCollectionExtensions
{
    /// <summary>
    /// 绑定 Redis 队列配置，注册共享连接及开放泛型队列服务。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configuration">用于读取 Redis 队列配置节的应用配置。</param>
    /// <returns>传入的服务集合，便于链式注册。</returns>
    internal static IServiceCollection AddRedisQueue(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RedisQueueOptions>()
            .Bind(configuration.GetSection(RedisQueueOptions.ConfigurationSectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString), "{{Product}}:Queue:Redis:ConnectionString is required.")
            .Validate(options => options.Database >= -1, "{{Product}}:Queue:Redis:Database must be -1 or a non-negative database index.")
            .ValidateOnStart();

        services.TryAddKeyedSingleton<IConnectionMultiplexer>(RedisQueueOptions.ConfigurationSectionName, (serviceProvider, _) =>
        {
            RedisQueueOptions options = serviceProvider.GetRequiredService<IOptions<RedisQueueOptions>>().Value;
            ConfigurationOptions redisConfiguration = ConfigurationOptions.Parse(options.ConnectionString);
            redisConfiguration.AbortOnConnectFail = false;

            return ConnectionMultiplexer.Connect(redisConfiguration);
        });
        services.TryAddSingleton(typeof(IQueueProvider<>), typeof(RedisQueueProvider<>));

        return services;
    }
}
