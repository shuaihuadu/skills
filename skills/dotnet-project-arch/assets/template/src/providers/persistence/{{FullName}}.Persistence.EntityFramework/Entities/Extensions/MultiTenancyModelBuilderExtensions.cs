// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

internal static class MultiTenancyModelBuilderExtensions
{
    private static readonly MethodInfo applyTenantFilter = typeof(MultiTenancyModelBuilderExtensions)
        .GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>
    /// 为模型中显式标记的租户归属实体注册具名过滤器。
    /// </summary>
    /// <remarks>
    /// 保留具体 DbContext 类型，使 EF 在复用模型时从当前查询的上下文读取租户标识。
    /// </remarks>
    internal static void ApplyMultiTenancyQueryFilters<TContext>(this ModelBuilder modelBuilder, TContext context)
        where TContext : DbContext, IQueryFilterProvider
    {
        foreach (IMutableEntityType entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenant).IsAssignableFrom(entityType.ClrType))
            {
                applyTenantFilter.MakeGenericMethod(entityType.ClrType, typeof(TContext)).Invoke(null, [modelBuilder, context]);
            }
        }
    }

    private static void ApplyTenantFilter<TEntity, TContext>(ModelBuilder modelBuilder, TContext context)
        where TEntity : class, ITenant
        where TContext : DbContext, IQueryFilterProvider
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(
            IQueryFilterProvider.TenantFilterName,
            entity => context.TenantId == null || entity.TenantId == context.TenantId);
    }
}
