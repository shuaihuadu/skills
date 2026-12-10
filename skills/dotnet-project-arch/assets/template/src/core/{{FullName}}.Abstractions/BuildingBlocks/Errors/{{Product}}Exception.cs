// Copyright (c) {{Company}}. All rights reserved.

using System.Globalization;

namespace {{FullName}};

/// <summary>
/// 表示 {{ProductDisplayName}} 核心层抛出的结构化业务或系统异常，携带稳定错误码与可公开的脱敏参数。
/// </summary>
/// <param name="descriptor">错误码及语义分类描述符。</param>
/// <param name="parameters">允许向调用方公开的脱敏参数字典，用于本地化文案渲染。</param>
/// <param name="fieldErrors">可选的字段级校验错误列表。</param>
/// <param name="diagnosticMessage">仅供服务端日志诊断使用的内部说明，不作为用户可见文案输出。</param>
/// <param name="innerException">引起当前异常的内部异常。</param>
public class {{Product}}Exception(
    ErrorDescriptor descriptor,
    IReadOnlyDictionary<string, object?>? parameters = null,
    IReadOnlyList<FieldError>? fieldErrors = null,
    string? diagnosticMessage = null,
    Exception? innerException = null)
    : Exception(BuildDiagnosticMessage(descriptor, parameters, diagnosticMessage), innerException)
{
    /// <summary>
    /// 获取稳定的机器可读错误码。
    /// </summary>
    public string Code { get; } = ValidateDescriptor(descriptor).Code;

    /// <summary>
    /// 获取错误语义分类。
    /// </summary>
    public ErrorKind Kind { get; } = ValidateDescriptor(descriptor).Kind;

    /// <summary>
    /// 获取允许向调用方公开的脱敏参数。
    /// </summary>
    public IReadOnlyDictionary<string, object?>? Params { get; } = parameters;

    /// <summary>
    /// 获取字段级校验错误列表。
    /// </summary>
    public IReadOnlyList<FieldError>? FieldErrors { get; } = fieldErrors;

    private static ErrorDescriptor ValidateDescriptor(ErrorDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return descriptor;
    }

    private static string BuildDiagnosticMessage(
        ErrorDescriptor descriptor,
        IReadOnlyDictionary<string, object?>? parameters,
        string? diagnosticMessage)
    {
        ErrorDescriptor validated = ValidateDescriptor(descriptor);
        if (!string.IsNullOrWhiteSpace(diagnosticMessage))
        {
            return diagnosticMessage;
        }

        if (parameters is null || parameters.Count == 0)
        {
            return validated.Code;
        }

        IEnumerable<string> formattedPairs = parameters.Select(entry =>
            $"{entry.Key}={FormatValue(entry.Value)}");
        return $"{validated.Code} ({string.Join(", ", formattedPairs)})";
    }

    private static string FormatValue(object? value)
    {
        return value switch
        {
            null => "null",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };
    }
}
