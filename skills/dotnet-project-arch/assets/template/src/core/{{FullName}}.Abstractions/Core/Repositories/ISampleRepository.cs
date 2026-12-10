// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义示例实体的纯数据仓储操作契约（仅包含 CRUD、分页查询与存在性判断，不包含业务规则）。
/// </summary>
public interface ISampleRepository
{
    /// <summary>
    /// 按唯一标识读取示例。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>匹配的示例；不存在时返回 <see langword="null"/>。</returns>
    Task<Sample?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 判断指定编码是否已存在。
    /// </summary>
    /// <param name="code">待检查的示例编码。</param>
    /// <param name="excludeId">需要排除的示例标识；更新校验时可传入当前记录标识，否则为 <see langword="null"/>。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>存在冲突编码时返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    Task<bool> ExistsByCodeAsync(string code, string? excludeId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 按可选关键词和状态分页读取示例列表。
    /// </summary>
    /// <param name="keyword">可选的编码或名称模糊搜索关键词。</param>
    /// <param name="status">可选的状态筛选条件。</param>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>分页后的示例集合。</returns>
    Task<PagedResult<Sample>> GetPagedListAsync(
        string? keyword = null,
        SampleStatus? status = null,
        int pageNumber = 1,
        int pageSize = Constants.PageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 持久化新增的示例记录。
    /// </summary>
    /// <param name="sample">待新增的示例领域模型。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>持久化后的示例领域模型。</returns>
    Task<Sample> AddAsync(Sample sample, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新已有示例记录。
    /// </summary>
    /// <param name="sample">包含最新字段值的示例领域模型。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>成功更新时返回最新示例；目标不存在时返回 <see langword="null"/>。</returns>
    Task<Sample?> UpdateAsync(Sample sample, CancellationToken cancellationToken = default);

    /// <summary>
    /// 按唯一标识删除示例记录。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>目标存在并成功删除时返回 <see langword="true"/>，否则返回 <see langword="false"/>。</returns>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
