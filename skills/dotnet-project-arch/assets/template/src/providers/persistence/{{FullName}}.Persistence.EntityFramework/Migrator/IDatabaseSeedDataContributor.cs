// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 为数据库初始化管线提供模块级种子数据。
/// </summary>
public interface IDatabaseSeedDataContributor
{
    /// <summary>
    /// 初始化当前模块拥有的种子数据。
    /// </summary>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>受影响数据表的初始化结果</returns>
    Task<IReadOnlyList<DataTableSeedResult>> SeedAsync(CancellationToken cancellationToken = default);
}
