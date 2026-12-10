// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 提供数据库初始化器的注册扩展。
/// </summary>
public static class DatabaseMigrationServiceCollectionExtensions
{
    /// <summary>
    /// 注册迁移执行器；宿主可另行注册模块种子数据贡献者。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>传入的服务集合，便于链式配置。</returns>
    public static IServiceCollection AddDbMigrationExecutor(this IServiceCollection services)
    {
        services.AddScoped<DatabaseMigrationExecutor>();
        return services;
    }
}
