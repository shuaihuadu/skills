// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Cache.Redis;

/// <summary>
/// 提供 Redis 缓存服务的依赖注入注册方法。
/// </summary>
internal static class ServiceCollectionExtensions
{
    /// <summary>
    /// 绑定 Redis 缓存配置，注册缓存专用的共享连接和缓存服务。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="configuration">包含 Redis 缓存配置节的应用配置。</param>
    /// <returns>传入的服务集合，便于链式注册。</returns>
    internal static IServiceCollection AddRedisCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RedisCacheOptions>()
            .Bind(configuration.GetSection(RedisCacheOptions.ConfigurationSectionName))
            .Validate(options => HasValidConnectionString(options.ConnectionString), "{{Product}}:Cache:Redis:ConnectionString must contain a valid Redis endpoint and options.")
            .Validate(options => options.Database >= -1, "{{Product}}:Cache:Redis:Database must be -1 or a non-negative database index.")
            .ValidateOnStart();

        // 使用缓存专用的服务键，避免宿主同时注册队列时误用队列连接。
        services.TryAddKeyedSingleton<IConnectionMultiplexer>(RedisCacheOptions.ConfigurationSectionName, (serviceProvider, _) =>
        {
            RedisCacheOptions options = serviceProvider.GetRequiredService<IOptions<RedisCacheOptions>>().Value;
            ConfigurationOptions redisConfiguration = ConfigurationOptions.Parse(options.ConnectionString);
            redisConfiguration.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(redisConfiguration);
        });
        services.TryAddSingleton<ICacheProvider, RedisCacheProvider>();

        return services;
    }

    private static bool HasValidConnectionString(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        try
        {
            return ConfigurationOptions.Parse(connectionString).EndPoints.Count > 0;
        }
        catch (ArgumentException)
        {
            // 校验消息使用固定文本，不回显可能包含凭据的连接字符串。
            return false;
        }
    }
}
