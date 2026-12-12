// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义示例领域的业务服务契约，负责参数规范化、唯一性校验与领域规则编排。
/// </summary>
public interface ISampleService
{
    /// <summary>
    /// 分页查询示例列表。
    /// </summary>
    /// <param name="keyword">可选的关键词。</param>
    /// <param name="status">可选的状态筛选条件。</param>
    /// <param name="pageNumber">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>分页后的示例集合。</returns>
    Task<PagedResult<SampleResponse>> GetPagedListAsync(
        string? keyword = null,
        SampleStatus? status = null,
        int pageNumber = 1,
        int pageSize = Constants.PageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 按唯一标识获取示例详情；不存在时抛出未找到异常。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>匹配的示例响应。</returns>
    Task<SampleResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建新的示例记录。
    /// </summary>
    /// <param name="request">示例创建请求。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>创建成功的示例响应。</returns>
    Task<SampleResponse> CreateAsync(
        SampleCreateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新既有示例记录。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="request">示例更新请求。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>更新后的示例响应。</returns>
    Task<SampleResponse> UpdateAsync(
        string id,
        SampleUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除指定示例记录；不存在时抛出未找到异常。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="cancellationToken">用于取消操作的令牌。</param>
    /// <returns>表示异步删除完成的任务。</returns>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
