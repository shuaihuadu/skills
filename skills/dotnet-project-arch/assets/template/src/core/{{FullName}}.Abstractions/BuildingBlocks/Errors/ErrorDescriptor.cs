// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 描述一个稳定的机器可读错误码及其语义分类。
/// </summary>
/// <param name="Code">稳定、低基数、脱敏的错误码，仅包含小写字母、数字、下划线和点号。</param>
/// <param name="Kind">错误语义分类。</param>
public sealed record ErrorDescriptor(string Code, ErrorKind Kind);
