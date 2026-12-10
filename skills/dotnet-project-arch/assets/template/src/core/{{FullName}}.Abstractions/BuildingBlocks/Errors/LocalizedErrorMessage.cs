// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示已完成多语言选择与参数占位符替换后的错误文案。
/// </summary>
/// <param name="Title">本地化后的简短错误标题。</param>
/// <param name="Detail">本地化后的详细错误说明与操作建议。</param>
public sealed record LocalizedErrorMessage(string Title, string Detail);
