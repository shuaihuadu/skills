// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// LIKE 查询的匹配模式。
/// </summary>
public enum LikePattern
{
    /// <summary>
    /// 包含匹配（<c>%value%</c>）。
    /// </summary>
    Contains,

    /// <summary>
    /// 前缀匹配（<c>value%</c>）。
    /// </summary>
    StartsWith,

    /// <summary>
    /// 后缀匹配（<c>%value</c>）。
    /// </summary>
    EndsWith,

    /// <summary>
    /// 自定义 LIKE 模式（通过 <see cref="StringValueLikePattern.CustomPattern"/> 指定模板）。
    /// </summary>
    Custom
}
