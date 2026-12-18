namespace {{FullName}};

/// <summary>定义示例资源的异步任务生产契约。</summary>
public interface ISampleQueueService
{
    /// <summary>验证目标存在后投递更新任务，成功只表示入队，不表示数据库更新完成。</summary>
    /// <param name="id">目标资源标识。</param>
    /// <param name="request">更新请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>投递任务。</returns>
    Task QueueUpdateAsync(string id, SampleUpdateRequest request, CancellationToken cancellationToken = default);
}
