// Copyright (c) {{Company}}. All rights reserved.

using System.ComponentModel.DataAnnotations;

namespace {{FullName}}.WebApi.Controllers.{{ApiVersionNs}};

/// <summary>
/// 表示创建示例资源的请求体。
/// </summary>
public sealed class SampleCreateRequest
{
    /// <summary>
    /// 获取或设置示例编码。
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置示例名称。
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置示例说明。
    /// </summary>
    [MaxLength(1000)]
    public string? Description { get; set; }
}
