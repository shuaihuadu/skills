// Copyright (c) {{Company}}. All rights reserved.

using System.Text.Json.Serialization;

namespace {{FullName}}.WebApi;

/// <summary>
/// 表示标准错误响应 <c>errors</c> 数组中的单个字段校验错误。
/// </summary>
/// <param name="Field">与请求 JSON 契约一致的字段路径（<c>camelCase</c>）。</param>
/// <param name="Code">字段校验规则错误码。</param>
/// <param name="Message">已按请求语言本地化的字段提示语。</param>
/// <param name="Params">允许公开的脱敏参数字典；无参数时省略序列化。</param>
public sealed record ApiFieldErrorResponse(
    string Field,
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, object?>? Params = null);
