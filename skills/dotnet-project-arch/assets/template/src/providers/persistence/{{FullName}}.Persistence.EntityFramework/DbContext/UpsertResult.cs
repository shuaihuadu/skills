// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 批量集合差量同步（Upsert）操作结果对象。
/// </summary>
/// <typeparam name="TKey">主键类型。</typeparam>
/// <param name="comparer">可选的主键相等比较器；为 <see langword="null"/> 时使用默认比较器。</param>
public sealed class UpsertResult<TKey>(IEqualityComparer<TKey>? comparer = null) where TKey : notnull
{
    /// <summary>
    /// 获取新增实体的主键集合。
    /// </summary>
    public HashSet<TKey> AddedKeys { get; } = [with(comparer)];

    /// <summary>
    /// 获取匹配并更新的现有实体主键集合。
    /// </summary>
    public HashSet<TKey> UpdatedKeys { get; } = [with(comparer)];

    /// <summary>
    /// 获取删除实体的主键集合。
    /// </summary>
    public HashSet<TKey> DeletedKeys { get; } = [with(comparer)];

    /// <summary>
    /// 获取一个值，指示本次差量同步是否包含任何新增、更新或删除项。
    /// </summary>
    public bool HasChanges => this.AddedKeys.Count > 0 || this.UpdatedKeys.Count > 0 || this.DeletedKeys.Count > 0;
}
