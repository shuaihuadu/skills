// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供 {{ProductDisplayName}} 模块的构建器扩展方法。
/// </summary>
public static class {{Product}}BuilderExtensions
{
    /// <summary>
    /// 根据应用配置注册缓存提供程序；选择默认值时注册 Redis 提供程序。
    /// </summary>
    /// <param name="builder">{{ProductDisplayName}} 服务构建器。</param>
    /// <returns>传入的构建器，便于链式配置。</returns>
    /// <exception cref="NotSupportedException">
    /// 配置的缓存提供程序类型不受支持。
    /// </exception>
    public static {{Product}}Builder UseCache(this {{Product}}Builder builder)
    {
        builder.Services.AddCache(builder.Configuration);

        return builder;
    }

    /// <summary>
    /// 根据应用配置注册队列提供程序；选择默认值时注册 Redis 提供程序。
    /// </summary>
    /// <param name="builder">{{ProductDisplayName}} 服务构建器。</param>
    /// <returns>传入的构建器，便于链式配置。</returns>
    /// <exception cref="NotSupportedException">
    /// 配置的队列提供程序类型不受支持。
    /// </exception>
    public static {{Product}}Builder UseQueue(this {{Product}}Builder builder)
    {
        builder.Services.AddQueue(builder.Configuration);

        return builder;
    }

    /// <summary>
    /// 使用启动时校验的密钥快照注册加密、完整性校验及密码哈希组件。
    /// </summary>
    /// <param name="builder">用于读取部署配置并注册安全组件的构建器。</param>
    /// <returns>传入的构建器，便于链式配置。</returns>
    /// <exception cref="InvalidOperationException">必需的密钥配置缺失或无效；本次调用不会添加任何安全组件。</exception>
    public static {{Product}}Builder UseSecurity(this {{Product}}Builder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSecurity(builder.Configuration);

        return builder;
    }

    /// <summary>
    /// 根据应用配置注册持久化提供程序，未指定时使用 PostgreSQL。
    /// </summary>
    /// <remarks>注册不连接数据库或执行迁移。</remarks>
    /// <param name="builder">{{ProductDisplayName}} 服务构建器。</param>
    /// <returns>传入的构建器，便于链式配置。</returns>
    /// <exception cref="InvalidOperationException">缺少提供程序配置节，或持久化配置无效。</exception>
    /// <exception cref="NotSupportedException">所选持久化提供程序未实现。</exception>
    public static {{Product}}Builder UsePersistence(this {{Product}}Builder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddPersistence(builder.Configuration);

        return builder;
    }

    private static IServiceCollection AddCache(this IServiceCollection services, IConfiguration configuration)
    {
        CacheProviderType providerType = configuration.GetValue<CacheProviderType>(
            $"{{{Product}}Options.ConfigurationSectionName}:{nameof({{Product}}Options.CacheProvider)}");

        switch (providerType)
        {
            case CacheProviderType.Default:
            case CacheProviderType.Redis:
                services.AddRedisCache(configuration);
                break;
            default:
                throw new NotSupportedException("Unsupported cache provider type.");
        }

        return services;
    }

    private static IServiceCollection AddQueue(this IServiceCollection services, IConfiguration configuration)
    {
        QueueProviderType providerType = configuration
            .GetRequiredSection({{Product}}Options.ConfigurationSectionName)
            .GetValue<QueueProviderType>(nameof({{Product}}Options.QueueProvider), QueueProviderType.Default);

        switch (providerType)
        {
            case QueueProviderType.Default:
            case QueueProviderType.Redis:
                services.AddRedisQueue(configuration);
                break;
            default:
                throw new NotSupportedException("Unsupported queue provider type");
        }

        return services;
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        PersistenceProviderType providerType = configuration
            .GetRequiredSection({{Product}}Options.ConfigurationSectionName)
            .GetValue(nameof({{Product}}Options.PersistenceProvider), PersistenceProviderType.PostgreSql);

        switch (providerType)
        {
            case PersistenceProviderType.PostgreSql:
                services.AddPostgreSqlPersistence(configuration);
                break;
            default:
                throw new NotSupportedException($"Persistence provider '{providerType}' is not supported.");
        }

        return services;
    }
}
