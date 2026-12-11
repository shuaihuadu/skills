// Copyright (c) {{Company}}. All rights reserved.

using Microsoft.AspNetCore.Mvc;

namespace {{FullName}}.WebApi.Controllers.{{ApiVersionNs}};

/// <summary>
/// 提供示例资源的 HTTP CRUD 接口，仅负责协议绑定与调用 <see cref="ISampleService"/>。
/// </summary>
/// <param name="sampleService">示例领域服务。</param>
public sealed class SamplesController(ISampleService sampleService) : ApiControllerBase
{
    /// <summary>
    /// 分页查询示例列表。
    /// </summary>
    /// <param name="keyword">可选的模糊搜索关键词。</param>
    /// <param name="status">可选的状态筛选条件。</param>
    /// <param name="pageNumber">页码，默认 1。</param>
    /// <param name="pageSize">每页数量，默认 20。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>分页后的示例响应。</returns>
    [HttpGet]
    public async Task<ActionResult<PagedResponse<SampleResponse>>> GetPagedListAsync(
        [FromQuery] string? keyword = null,
        [FromQuery] SampleStatus? status = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = Constants.PageSize,
        CancellationToken cancellationToken = default)
    {
        PagedResult<Sample> result = await sampleService.GetPagedListAsync(keyword, status, pageNumber, pageSize, cancellationToken);
        SampleResponse[] items = [.. result.Items.Select(SampleResponse.FromModel)];
        return this.Ok(new PagedResponse<SampleResponse>(items, result.TotalCount, result.PageNumber, result.PageSize));
    }

    /// <summary>
    /// 按唯一标识获取示例详情。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>示例详情响应。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<SampleResponse>> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        Sample sample = await sampleService.GetByIdAsync(id, cancellationToken);
        return this.Ok(SampleResponse.FromModel(sample));
    }

    /// <summary>
    /// 创建新的示例资源。
    /// </summary>
    /// <param name="request">创建请求体。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>创建成功的示例详情响应。</returns>
    [HttpPost]
    public async Task<ActionResult<SampleResponse>> CreateAsync(
        [FromBody] SampleCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        Sample created = await sampleService.CreateAsync(request.Code, request.Name, request.Description, cancellationToken);
        SampleResponse response = SampleResponse.FromModel(created);
        return this.StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>
    /// 更新既有示例资源。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="request">更新请求体。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>更新后的示例详情响应。</returns>
    [HttpPut("{id}")]
    public async Task<ActionResult<SampleResponse>> UpdateAsync(
        string id,
        [FromBody] SampleUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        Sample updated = await sampleService.UpdateAsync(id, request.Name, request.Description, request.Status, cancellationToken);
        return this.Ok(SampleResponse.FromModel(updated));
    }

    /// <summary>
    /// 删除指定示例资源。
    /// </summary>
    /// <param name="id">示例唯一标识。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>无内容响应。</returns>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        await sampleService.DeleteAsync(id, cancellationToken);
        return this.NoContent();
    }
}
