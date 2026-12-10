// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>组合仓储查询的关键词条件，并按页码读取已排序的结果。</summary>
internal static class RepositoryQueryExtensions
{
    /// <summary>将现有筛选条件和可选的多字段关键词条件应用到查询，不修改调用方传入的筛选对象。</summary>
    /// <typeparam name="TEntity">查询实体类型。</typeparam>
    /// <param name="query">待筛选的查询。</param>
    /// <param name="filter">现有筛选条件。</param>
    /// <param name="keyword">搜索关键词；非空白时按固定区域性转为小写。</param>
    /// <param name="fields">参与关键词匹配的字段表达式；若需忽略大小写，表达式也应将字段转为小写。</param>
    /// <returns>应用筛选条件后的查询，尚未执行。</returns>
    internal static IQueryable<TEntity> ApplyFilter<TEntity>(this IQueryable<TEntity> query, QueryFilter<TEntity> filter, string? keyword, params Expression<Func<TEntity, string?>>[] fields)
    {
        query = query.ApplyFilter(filter);
        if (!string.IsNullOrWhiteSpace(keyword) && fields.Length > 0)
        {
            StringValueLikePattern pattern = new() { Term = keyword.ToLowerInvariant() };
            QueryFilter<TEntity> keywordFilter = new();
            keywordFilter.StringLikeAnyGroups.Add(fields.ToDictionary(field => field, _ => pattern));
            query = query.ApplyFilter(keywordFilter);
        }

        return query;
    }

    /// <summary>统计查询的总记录数，并读取指定页的数据。</summary>
    /// <typeparam name="TEntity">查询实体类型。</typeparam>
    /// <typeparam name="TModel">分页结果中的模型类型。</typeparam>
    /// <param name="query">已按稳定顺序排序的查询；排序及同值时的顺序由调用方确定。</param>
    /// <param name="pageNumber">从 1 开始的页码；小于 1 时取 1。</param>
    /// <param name="pageSize">每页记录数；小于 1 时取 <see cref="Constants.PageSize"/>。</param>
    /// <param name="map">将查询结果中的实体转换为模型的函数，在数据读取后执行。</param>
    /// <param name="projection">可选的数据库投影，用于限制分页查询读取的字段。</param>
    /// <param name="cancellationToken">用于取消数据库查询的令牌。</param>
    /// <returns>包含实际页码、页大小、当前页数据及总记录数的分页结果；超出末页时当前页数据为空。</returns>
    internal static async Task<PagedResult<TModel>> GetPagedResultAsync<TEntity, TModel>(
        this IOrderedQueryable<TEntity> query, int pageNumber, int pageSize, Func<TEntity, TModel> map,
        Expression<Func<TEntity, TEntity>>? projection = null, CancellationToken cancellationToken = default) where TEntity : class
    {
        pageNumber = Math.Max(pageNumber, 1);
        pageSize = pageSize < 1 ? Constants.PageSize : pageSize;

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        long offset = (long)(pageNumber - 1) * pageSize;
        if (offset >= totalCount)
        {
            return new PagedResult<TModel>([], totalCount, pageNumber, pageSize);
        }

        IQueryable<TEntity> pageQuery = query.Skip((int)offset).Take(pageSize);
        if (projection is not null)
        {
            pageQuery = pageQuery.Select(projection);
        }

        List<TEntity> rows = await pageQuery.ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedResult<TModel>([.. rows.Select(map)], totalCount, pageNumber, pageSize);
    }
}
