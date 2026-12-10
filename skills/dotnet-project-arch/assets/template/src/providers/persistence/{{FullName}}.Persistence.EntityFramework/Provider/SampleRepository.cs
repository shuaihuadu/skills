// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 基于 EF Core 的示例数据仓储实现，仅负责纯数据访问与实体映射。
/// </summary>
/// <param name="dbContextFactory">数据库上下文工厂。</param>
internal sealed class SampleRepository(I{{Product}}DbContextFactory dbContextFactory) : ISampleRepository
{
    /// <inheritdoc />
    public async Task<Sample?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        using {{Product}}DbContext context = dbContextFactory.Build();
        SampleEntity? entity = await context.Samples
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            .ConfigureAwait(false);

        return entity?.ToModel();
    }

    /// <inheritdoc />
    public async Task<bool> ExistsByCodeAsync(string code, string? excludeId = null, CancellationToken cancellationToken = default)
    {
        using {{Product}}DbContext context = dbContextFactory.Build();
        IQueryable<SampleEntity> query = context.Samples.Where(item => item.Code == code);
        if (excludeId is not null)
        {
            query = query.Where(item => item.Id != excludeId);
        }

        return await query.AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<PagedResult<Sample>> GetPagedListAsync(
        string? keyword = null,
        SampleStatus? status = null,
        int pageNumber = 1,
        int pageSize = Constants.PageSize,
        CancellationToken cancellationToken = default)
    {
        using {{Product}}DbContext context = dbContextFactory.Build();
        QueryFilter<SampleEntity> filter = new();
        if (status.HasValue)
        {
            filter.ExactMatchFilters[item => item.Status] = status.Value;
        }

        IOrderedQueryable<SampleEntity> query = context.Samples
            .ApplyFilter(filter, keyword, item => item.Code.ToLower(), item => item.Name.ToLower())
            .OrderByDescending(item => item.CreatedTime)
            .ThenBy(item => item.Id);

        return await query.GetPagedResultAsync(
            pageNumber,
            pageSize,
            entity => entity.ToModel(),
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Sample> AddAsync(Sample sample, CancellationToken cancellationToken = default)
    {
        using {{Product}}DbContext context = dbContextFactory.Build();
        SampleEntity entity = sample.ToEntity();
        context.Samples.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return entity.ToModel();
    }

    /// <inheritdoc />
    public async Task<Sample?> UpdateAsync(Sample sample, CancellationToken cancellationToken = default)
    {
        using {{Product}}DbContext context = dbContextFactory.Build();
        SampleEntity? entity = await context.Samples
            .AsTracking()
            .FirstOrDefaultAsync(item => item.Id == sample.Id, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
        {
            return null;
        }

        entity.Name = sample.Name;
        entity.Description = sample.Description;
        entity.Status = sample.Status;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return entity.ToModel();
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        using {{Product}}DbContext context = dbContextFactory.Build();
        int affected = await context.Samples
            .Where(item => item.Id == id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return affected > 0;
    }
}
