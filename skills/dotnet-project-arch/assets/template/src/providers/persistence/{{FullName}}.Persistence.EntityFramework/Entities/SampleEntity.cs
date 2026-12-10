// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 表示示例资源的持久化实体。
/// </summary>
// {{#IF_TENANT}}
internal sealed class SampleEntity : TenantAuditMetaEntityBase
// {{#ELSE_TENANT}}
internal sealed class SampleEntity : AuditMetaEntityBase
// {{#ENDIF_TENANT}}
{
    /// <summary>
    /// 获取或设置示例唯一标识。
    /// </summary>
    [Comment("示例唯一标识")]
    [MaxLength(36)]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置示例编码。
    /// </summary>
    [Comment("示例编码")]
    [MaxLength(64)]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置示例名称。
    /// </summary>
    [Comment("示例名称")]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 获取或设置示例说明。
    /// </summary>
    [Comment("示例说明")]
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// 获取或设置示例状态。
    /// </summary>
    [Comment("示例状态（Active / Disabled）")]
    public SampleStatus Status { get; set; } = SampleStatus.Active;
}
