// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 为新增实体补齐租户和审计字段；为修改实体刷新修改审计，并阻止更新创建信息和租户标识。
/// </summary>
/// <remarks>
/// 仅作用于通过变更跟踪器保存的实体；批量更新和删除不经过本拦截器。
/// </remarks>
internal sealed class EntityContextSaveChangesInterceptor : SaveChangesInterceptor
{
    internal static EntityContextSaveChangesInterceptor Instance { get; } = new();

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyEntityContext(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ApplyEntityContext(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void ApplyEntityContext(DbContext? dbContext)
    {
        if (dbContext is not IAuditContext auditContext)
        {
            return;
        }

// {{#IF_TENANT}}
        string? tenantId = auditContext.TenantId;
// {{#ENDIF_TENANT}}
        string? userId = auditContext.UserId;
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (EntityEntry entry in dbContext.ChangeTracker.Entries())
        {
            switch (entry.State)
            {
                case EntityState.Added:
// {{#IF_TENANT}}
                    ApplyAddedContext(entry, tenantId, userId, now);
// {{#ELSE_TENANT}}
                    ApplyAddedContext(entry, userId, now);
// {{#ENDIF_TENANT}}
                    break;

                case EntityState.Modified:
                    ApplyModifiedContext(entry, userId, now);
                    break;
            }
        }
    }

// {{#IF_TENANT}}
    private static void ApplyAddedContext(EntityEntry entry, string? tenantId, string? userId, DateTimeOffset now)
    {
        if (tenantId is not null && entry.Entity is ITenant tenantEntity && string.IsNullOrEmpty(tenantEntity.TenantId))
        {
            entry.Property(nameof(ITenant.TenantId)).CurrentValue = tenantId;
        }
// {{#ELSE_TENANT}}
    private static void ApplyAddedContext(EntityEntry entry, string? userId, DateTimeOffset now)
    {
// {{#ENDIF_TENANT}}

        if (entry.Entity is AuditMetaEntityBase auditEntity)
        {
            auditEntity.Creator ??= userId;
            auditEntity.CreatedTime = auditEntity.CreatedTime == default ? now : auditEntity.CreatedTime;
            auditEntity.Modifier ??= userId;
            auditEntity.ModifiedTime = auditEntity.ModifiedTime == default ? now : auditEntity.ModifiedTime;
        }
    }

    private static void ApplyModifiedContext(EntityEntry entry, string? userId, DateTimeOffset now)
    {
        if (entry.Entity is AuditMetaEntityBase)
        {
            entry.Property(nameof(AuditMetaEntityBase.Creator)).IsModified = false;
            entry.Property(nameof(AuditMetaEntityBase.CreatedTime)).IsModified = false;
            entry.Property(nameof(AuditMetaEntityBase.Modifier)).CurrentValue = userId;
            entry.Property(nameof(AuditMetaEntityBase.ModifiedTime)).CurrentValue = now;
        }
// {{#IF_TENANT}}

        if (entry.Entity is ITenant)
        {
            entry.Property(nameof(ITenant.TenantId)).IsModified = false;
        }
// {{#ENDIF_TENANT}}
    }
}
