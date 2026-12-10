// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 字符串模糊匹配（LIKE）查询条件配置。
/// </summary>
public class StringValueLikePattern
{
    /// <summary>
    /// 获取或设置搜索关键词；为空或空白时忽略该条件。
    /// </summary>
    public string? Term { get; set; }

    /// <summary>
    /// 获取或设置 LIKE 匹配模式，默认为 <see cref="LikePattern.Contains"/>。
    /// </summary>
    public LikePattern Pattern { get; set; } = LikePattern.Contains;

    /// <summary>
    /// 获取或设置自定义 LIKE 模板；当 <see cref="Pattern"/> 为 <see cref="LikePattern.Custom"/> 时生效，
    /// 模板中的 <c>{value}</c> 占位符会被替换为去首尾空白后的 <see cref="Term"/>，可为 <see langword="null"/>。
    /// </summary>
    public string? CustomPattern { get; set; }
}
