// Copyright (c) {{Company}}. All rights reserved.

using System.ComponentModel.DataAnnotations;

namespace {{FullName}};

/// <summary>表示更新示例的业务请求。</summary>
public sealed class SampleUpdateRequest
{
    /// <summary>获取或设置示例名称。</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>获取或设置示例说明。</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>获取或设置示例状态。</summary>
    public SampleStatus Status { get; set; } = SampleStatus.Active;
}