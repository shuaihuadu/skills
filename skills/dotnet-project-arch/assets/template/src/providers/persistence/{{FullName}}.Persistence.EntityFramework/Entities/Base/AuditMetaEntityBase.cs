// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 提供持久化实体共用的创建与修改审计字段。
/// </summary>
internal abstract class AuditMetaEntityBase
{
    /// <summary>
    /// 获取或设置记录创建者的标识。
    /// </summary>
    [Comment("可信上下文提供的创建者稳定标识")]
    [MaxLength(64)]
    public string? Creator { get; set; }

    /// <summary>
    /// 获取或设置记录创建的 UTC 时间。
    /// </summary>
    [Comment("记录创建的 UTC 时间")]
    public DateTimeOffset CreatedTime { get; set; }

    /// <summary>
    /// 获取或设置记录最近修改者的标识。
    /// </summary>
    [Comment("可信上下文提供的最近修改者稳定标识")]
    [MaxLength(64)]
    public string? Modifier { get; set; }

    /// <summary>
    /// 获取或设置记录最近修改的 UTC 时间。
    /// </summary>
    [Comment("记录最近修改的 UTC 时间")]
    public DateTimeOffset ModifiedTime { get; set; }
}
