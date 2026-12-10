// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示从多语言资源文件中读取的原始错误文案模板。
/// </summary>
/// <param name="Title">简短错误标题模板。</param>
/// <param name="Detail">详细错误说明及下一步建议模板。</param>
public sealed record ErrorMessageTemplate(string Title, string Detail);
