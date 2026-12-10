// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 面向 EF Core <see cref="DbContext"/> 的集合差量同步（Upsert）与待删除键计算扩展方法。
/// </summary>
public static class DbContextExtensions
{
// {{#IF_TENANT}}
    private static readonly string[] defaultPreservedProperties = ["Creator", "CreatedTime", "TenantId"];
// {{#ELSE_TENANT}}
    private static readonly string[] defaultPreservedProperties = ["Creator", "CreatedTime"];
// {{#ENDIF_TENANT}}

    /// <summary>
    /// 按主键对指定范围内的实体集合执行差量同步（新增、更新与删除），变更写入 <see cref="DbContext.ChangeTracker"/>，由调用方统一提交。
    /// </summary>
    /// <typeparam name="TEntity">实体类型。</typeparam>
    /// <typeparam name="TKey">
    /// 主键类型；复合主键可使用具备值相等语义的记录类型（例如 <c>record CompositeKey(int Part1, string Part2)</c>）。
    /// </typeparam>
    /// <param name="context">数据库上下文。</param>
    /// <param name="incomingEntities">目标全量实体集合。</param>
    /// <param name="existingPredicate">筛选当前同步作用域内现有实体的查询条件。</param>
    /// <param name="keySelector">提取实体主键的委托。</param>
    /// <param name="preservedProperties">
    /// 更新现有实体时保持原值不被覆盖的属性名称集合；为 <see langword="null"/> 时默认保留 <c>Creator</c>、<c>CreatedTime</c> 与 <c>TenantId</c>。
    /// </param>
    /// <param name="keyComparer">可选的主键相等比较器；为 <see langword="null"/> 时使用 <see cref="EqualityComparer{T}.Default"/>。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>包含新增、更新与删除主键集合的 <see cref="UpsertResult{TKey}"/>。</returns>
    public static async Task<UpsertResult<TKey>> UpsertAsync<TEntity, TKey>(
        this DbContext context,
        IEnumerable<TEntity> incomingEntities,
        Expression<Func<TEntity, bool>> existingPredicate,
        Func<TEntity, TKey> keySelector,
        IReadOnlyCollection<string>? preservedProperties = null,
        IEqualityComparer<TKey>? keyComparer = null,
        CancellationToken cancellationToken = default)
        where TEntity : class
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(incomingEntities);
        ArgumentNullException.ThrowIfNull(existingPredicate);
        ArgumentNullException.ThrowIfNull(keySelector);

        IEqualityComparer<TKey> effectiveComparer = keyComparer ?? EqualityComparer<TKey>.Default;
        HashSet<string> effectivePreservedProperties = new(
            preservedProperties ?? defaultPreservedProperties,
            StringComparer.Ordinal);
        UpsertResult<TKey> result = new(effectiveComparer);

        // 提前单次物化，避免多次枚举传入的惰性集合造成重复构造或键值漂移
        IReadOnlyList<TEntity> incomingList = incomingEntities as IReadOnlyList<TEntity> ?? [.. incomingEntities];
        HashSet<TKey> incomingKeys = CollectUniqueIncomingKeys(incomingList, keySelector, effectiveComparer);

        DbSet<TEntity> dbSet = context.Set<TEntity>();

        // 显式开启 AsTracking，兼容默认 NoTracking 的 DbContext
        List<TEntity> existingEntities = await dbSet
            .Where(existingPredicate)
            .AsTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<TKey, TEntity> existingMap = BuildExistingEntityMap(existingEntities, keySelector, effectiveComparer);

        RemoveDeletedEntities(dbSet, existingMap, incomingKeys, result);

        List<TEntity> toAdd = [];

        foreach (TEntity entity in incomingList)
        {
            TKey key = keySelector(entity);

            if (IsKeyDefault(key) || !existingMap.TryGetValue(key, out TEntity? existingEntity))
            {
                toAdd.Add(entity);
                result.AddedKeys.Add(key);
                continue;
            }

            UpdateTrackedEntity(context, existingEntity, entity, effectivePreservedProperties);
            result.UpdatedKeys.Add(key);
        }

        if (toAdd.Count > 0)
        {
            // 按 EF Core 最佳实践使用同步 AddRange（非 HiLo 序列值生成器无需异步状态机开销）
            dbSet.AddRange(toAdd);
        }

        return result;
    }

    /// <summary>
    /// 计算数据库中已存在但未出现在传入集合中的待删除实体主键集合（只读无追踪查询）。
    /// </summary>
    /// <typeparam name="TEntity">实体类型。</typeparam>
    /// <typeparam name="TKey">主键类型。</typeparam>
    /// <param name="context">数据库上下文。</param>
    /// <param name="incomingEntities">目标实体集合。</param>
    /// <param name="existingPredicate">筛选现有实体的查询条件。</param>
    /// <param name="keySelector">提取实体主键的委托。</param>
    /// <param name="keyComparer">可选的主键相等比较器；为 <see langword="null"/> 时使用 <see cref="EqualityComparer{T}.Default"/>。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>待删除实体的主键集合。</returns>
    public static async Task<HashSet<TKey>> GetToDeleteKeysAsync<TEntity, TKey>(
        this DbContext context,
        IEnumerable<TEntity> incomingEntities,
        Expression<Func<TEntity, bool>> existingPredicate,
        Func<TEntity, TKey> keySelector,
        IEqualityComparer<TKey>? keyComparer = null,
        CancellationToken cancellationToken = default)
        where TEntity : class
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(incomingEntities);
        ArgumentNullException.ThrowIfNull(existingPredicate);
        ArgumentNullException.ThrowIfNull(keySelector);

        IEqualityComparer<TKey> effectiveComparer = keyComparer ?? EqualityComparer<TKey>.Default;

        List<TEntity> existingEntities = await context.Set<TEntity>()
            .Where(existingPredicate)
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        HashSet<TKey> toDeleteKeys = new(existingEntities.Count, effectiveComparer);
        foreach (TEntity existing in existingEntities)
        {
            toDeleteKeys.Add(keySelector(existing));
        }

        foreach (TEntity incoming in incomingEntities)
        {
            TKey key = keySelector(incoming);
            if (!IsKeyDefault(key))
            {
                toDeleteKeys.Remove(key);
            }
        }

        return toDeleteKeys;
    }

    private static HashSet<TKey> CollectUniqueIncomingKeys<TEntity, TKey>(
        IReadOnlyList<TEntity> incomingEntities,
        Func<TEntity, TKey> keySelector,
        IEqualityComparer<TKey> keyComparer)
        where TKey : notnull
    {
        HashSet<TKey> incomingKeys = new(incomingEntities.Count, keyComparer);

        foreach (TEntity entity in incomingEntities)
        {
            TKey key = keySelector(entity);
            if (!IsKeyDefault(key) && !incomingKeys.Add(key))
            {
                throw new ArgumentException(
                    $"Incoming entities contain a duplicate key '{key}'.",
                    nameof(incomingEntities));
            }
        }

        return incomingKeys;
    }

    private static Dictionary<TKey, TEntity> BuildExistingEntityMap<TEntity, TKey>(
        List<TEntity> existingEntities,
        Func<TEntity, TKey> keySelector,
        IEqualityComparer<TKey> keyComparer)
        where TKey : notnull
    {
        Dictionary<TKey, TEntity> map = new(existingEntities.Count, keyComparer);
        foreach (TEntity existing in existingEntities)
        {
            map[keySelector(existing)] = existing;
        }

        return map;
    }

    private static void RemoveDeletedEntities<TEntity, TKey>(
        DbSet<TEntity> dbSet,
        Dictionary<TKey, TEntity> existingMap,
        HashSet<TKey> incomingKeys,
        UpsertResult<TKey> result)
        where TEntity : class
        where TKey : notnull
    {
        List<TEntity> toDelete = [];

        foreach (KeyValuePair<TKey, TEntity> entry in existingMap)
        {
            if (!incomingKeys.Contains(entry.Key))
            {
                toDelete.Add(entry.Value);
                result.DeletedKeys.Add(entry.Key);
            }
        }

        if (toDelete.Count > 0)
        {
            dbSet.RemoveRange(toDelete);
        }
    }

    private static void UpdateTrackedEntity<TEntity>(
        DbContext context,
        TEntity existingEntity,
        TEntity incomingEntity,
        HashSet<string> preservedProperties)
        where TEntity : class
    {
        EntityEntry<TEntity> entry = context.Entry(existingEntity);

        foreach (IProperty property in entry.Metadata.GetProperties())
        {
            // 跳过主键/替代键、影子属性以及受保护属性，避免触发 EF Core 主键修改异常或污染内存中的原始审计值
            if (property.IsKey()
                || property.IsShadowProperty()
                || preservedProperties.Contains(property.Name))
            {
                continue;
            }

            object? incomingValue = property.GetGetter().GetClrValue(incomingEntity);
            PropertyEntry propertyEntry = entry.Property(property.Name);
            propertyEntry.CurrentValue = incomingValue;
        }
    }

    private static bool IsKeyDefault<TKey>(TKey key)
    {
        return EqualityComparer<TKey>.Default.Equals(key, default);
    }
}
