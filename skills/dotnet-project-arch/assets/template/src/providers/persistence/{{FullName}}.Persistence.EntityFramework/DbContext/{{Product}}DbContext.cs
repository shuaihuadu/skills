// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 定义持久化关系模型；数据库连接由具体提供程序配置。
/// </summary>
/// <param name="options">具体数据库提供程序构造的上下文选项。</param>
// {{#IF_TENANT}}
public abstract partial class {{Product}}DbContext(DbContextOptions options) : DbContext(options), IAuditContext, IQueryFilterProvider
{
    /// <summary>
    /// 获取由宿主提供的可信租户标识；平台操作不绑定租户，授权由调用方完成。
    /// </summary>
    public string? TenantId { get; init; }
// {{#ELSE_TENANT}}
public abstract partial class {{Product}}DbContext(DbContextOptions options) : DbContext(options), IAuditContext
{
// {{#ENDIF_TENANT}}

    /// <inheritdoc cref="IAuditContext.UserId" />
    public string? UserId { get; init; }

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        optionsBuilder.AddInterceptors(EntityContextSaveChangesInterceptor.Instance);
        optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 在此处通过 modelBuilder.ApplyConfiguration(...) 注册业务实体配置。
// {{#IF_SAMPLE}}
        modelBuilder.ApplyConfiguration(new SampleEntityConfiguration());
// {{#ENDIF_SAMPLE}}
// {{#IF_TENANT}}

        modelBuilder.ApplyMultiTenancyQueryFilters(this);
// {{#ENDIF_TENANT}}
    }

    /// <summary>
    /// 直接执行批量更新，将修改者和修改时间写入同一条更新语句。
    /// </summary>
    /// <typeparam name="TEntity">具有创建与修改审计字段的实体类型。</typeparam>
    /// <param name="query">调用方在当前上下文中构造的查询，负责限定待更新的记录。</param>
    /// <param name="setters">配置当前实体的业务属性更新，不得设置键、归属或审计字段。</param>
    /// <param name="requireMatch">是否要求至少更新一行。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>受影响的行数。</returns>
    /// <exception cref="DbUpdateConcurrencyException">要求命中但没有更新任何行。</exception>
    internal async Task<int> ExecuteAuditUpdateAsync<TEntity>(IQueryable<TEntity> query, Action<UpdateSettersBuilder<TEntity>> setters, bool requireMatch = true, CancellationToken cancellationToken = default)
        where TEntity : AuditMetaEntityBase
    {
        string? modifier = this.UserId;
        DateTimeOffset modifiedTime = DateTimeOffset.UtcNow;
        int affected = await query.ExecuteUpdateAsync(builder =>
        {
            setters(builder);
            builder.SetProperty(entity => entity.Modifier, modifier);
            builder.SetProperty(entity => entity.ModifiedTime, modifiedTime);
        }, cancellationToken).ConfigureAwait(false);

        if (requireMatch && affected == 0)
        {
            throw new DbUpdateConcurrencyException($"Update on '{typeof(TEntity).Name}' affected 0 rows.");
        }

        return affected;
    }
}
