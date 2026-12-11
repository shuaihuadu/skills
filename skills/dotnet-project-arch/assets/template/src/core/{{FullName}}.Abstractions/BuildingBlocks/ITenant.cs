// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 标记必须归属于单个租户的持久化实体。
/// </summary>
public interface ITenant
{
    /// <summary>
    /// 获取所属租户的标识。
    /// </summary>
    string TenantId { get; }
}
