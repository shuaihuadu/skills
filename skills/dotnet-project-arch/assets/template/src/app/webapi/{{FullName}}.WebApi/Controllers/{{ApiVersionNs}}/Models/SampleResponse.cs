// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.WebApi.Controllers.{{ApiVersionNs}};

/// <summary>
/// 表示对外输出的示例资源契约。
/// </summary>
/// <param name="Id">示例唯一标识。</param>
/// <param name="Code">示例编码。</param>
/// <param name="Name">示例名称。</param>
/// <param name="Description">示例说明。</param>
/// <param name="Status">示例状态名称。</param>
/// <param name="CreatedTime">记录创建的 UTC 时间。</param>
/// <param name="ModifiedTime">记录最近修改的 UTC 时间。</param>
public sealed record SampleResponse(
    string Id,
    string Code,
    string Name,
    string? Description,
    string Status,
    DateTimeOffset CreatedTime,
    DateTimeOffset ModifiedTime)
{
    /// <summary>
    /// 从领域模型创建输出响应。
    /// </summary>
    /// <param name="sample">示例领域模型。</param>
    /// <returns>示例输出契约。</returns>
    public static SampleResponse FromModel(Sample sample)
    {
        return new SampleResponse(
            sample.Id,
            sample.Code,
            sample.Name,
            sample.Description,
            sample.Status.ToString(),
            sample.CreatedTime,
            sample.ModifiedTime);
    }
}
