// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 提供 EF Core 持久化服务的通用注册扩展。
/// </summary>
internal static class EntityFrameworkServiceCollectionExtensions
{
    /// <summary>
    /// 注册按作用域复用的上下文工厂，以及按次创建的持久化提供程序和仓储。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <param name="dbContextFactoryBuilder">为当前作用域创建上下文工厂的委托。</param>
    /// <param name="serviceId">服务键；为 <see langword="null"/> 时注册默认无键服务。</param>
    /// <returns>传入的服务集合，便于链式配置。</returns>
    internal static IServiceCollection AddEntityFrameworkPersistence(
        this IServiceCollection services,
        Func<IServiceProvider, I{{Product}}DbContextFactory> dbContextFactoryBuilder,
        string? serviceId = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(dbContextFactoryBuilder);

        services.TryAddKeyedScoped<I{{Product}}DbContextFactory>(serviceId, (serviceProvider, _) => dbContextFactoryBuilder(serviceProvider));

        services.TryAddKeyedTransient<IPersistenceProvider, EntityFrameworkPersistenceProvider>(serviceId);

        // 在此处注册业务仓储。
// {{#IF_SAMPLE}}
        services.TryAddKeyedTransient<ISampleRepository, SampleRepository>(serviceId);
// {{#ENDIF_SAMPLE}}
        return services;
    }
}
