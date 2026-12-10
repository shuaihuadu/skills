// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供业务标识的 GUID 生成和格式化方法。
/// </summary>
public static class GuidExtensions
{
    extension(Guid)
    {
        /// <summary>
        /// 生成带连字符的 36 字符小写业务标识。
        /// </summary>
        /// <returns>由新 GUID 生成的业务标识。</returns>
        public static string NewBusinessId() => Guid.NewGuid().ToBusinessId();
    }

    /// <summary>
    /// 将 GUID 转换为带连字符的 36 字符小写业务标识。
    /// </summary>
    /// <param name="guid">要格式化的 GUID。</param>
    /// <returns>使用 D 格式表示的业务标识。</returns>
    public static string ToBusinessId(this Guid guid) => guid.ToString("D");
}
