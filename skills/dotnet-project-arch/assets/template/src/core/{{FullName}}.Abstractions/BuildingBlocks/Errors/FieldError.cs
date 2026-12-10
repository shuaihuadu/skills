// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 描述单个请求字段的校验失败信息。
/// </summary>
/// <param name="Field">与请求契约一致的字段路径（如 <c>displayName</c> 或 <c>rules[0].errorCode</c>）。</param>
/// <param name="Code">字段校验错误码（通常为 <c>validation.*</c>）。</param>
/// <param name="Params">允许向调用方公开的脱敏参数，用于本地化模板渲染。</param>
public sealed record FieldError(
    string Field,
    string Code,
    IReadOnlyDictionary<string, object?>? Params = null);
