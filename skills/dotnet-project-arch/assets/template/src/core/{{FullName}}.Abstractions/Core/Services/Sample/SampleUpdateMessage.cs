namespace {{FullName}};

/// <summary>表示示例资源更新消息的强类型载荷。</summary>
/// <param name="Id">目标资源标识。</param>
/// <param name="Request">需要应用的更新。</param>
public sealed record SampleUpdateMessage(string Id, SampleUpdateRequest Request);
