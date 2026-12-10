// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示示例领域模型，演示从 API 到仓储的分层契约。
/// </summary>
/// <param name="Id">示例唯一标识。</param>
/// <param name="Code">示例编码，在同一作用域内唯一。</param>
/// <param name="Name">示例名称。</param>
/// <param name="Description">示例说明；未提供时为 <see langword="null"/>。</param>
/// <param name="Status">示例当前状态。</param>
/// <param name="CreatedTime">记录创建的 UTC 时间。</param>
/// <param name="ModifiedTime">记录最近修改的 UTC 时间。</param>
public sealed record Sample(
    string Id,
    string Code,
    string Name,
    string? Description,
    SampleStatus Status,
    DateTimeOffset CreatedTime,
    DateTimeOffset ModifiedTime);
