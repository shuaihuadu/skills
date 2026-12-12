// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>表示业务服务输出的示例契约。</summary>
/// <param name="Id">示例唯一标识。</param>
/// <param name="Code">示例编码。</param>
/// <param name="Name">示例名称。</param>
/// <param name="Description">示例说明。</param>
/// <param name="Status">示例状态名称。</param>
/// <param name="CreatedTime">记录创建时间。</param>
/// <param name="ModifiedTime">记录最近修改时间。</param>
public sealed record SampleResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    string Status,
    DateTimeOffset CreatedTime,
    DateTimeOffset ModifiedTime);