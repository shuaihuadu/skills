// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <inheritdoc />
internal abstract class TenantAuditMetaEntityBase : AuditMetaEntityBase, ITenant
{
    /// <inheritdoc />
    [MaxLength(36)]
    [Comment("租户编号")]
    [Required]
    public string TenantId { get; set; } = string.Empty;
}
