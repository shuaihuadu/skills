// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

// {{#IF_TENANT}}
/// <summary>
/// 提供保存拦截器所需的操作者和租户身份。
/// </summary>
// {{#ELSE_TENANT}}
/// <summary>
/// 提供保存拦截器所需的操作者身份。
/// </summary>
// {{#ENDIF_TENANT}}
internal interface IAuditContext
{
    /// <summary>
    /// 获取当前操作者的可信稳定标识；无法识别时为 <see langword="null"/>。
    /// </summary>
    string? UserId { get; }
// {{#IF_TENANT}}

    /// <summary>
    /// 获取当前可信租户的标识；未绑定租户时为 <see langword="null"/>。
    /// </summary>
    string? TenantId { get; }
// {{#ENDIF_TENANT}}
}
