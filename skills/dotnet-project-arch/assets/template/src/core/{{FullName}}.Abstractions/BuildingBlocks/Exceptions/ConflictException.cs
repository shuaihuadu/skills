// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示业务操作与当前资源状态或唯一性约束冲突。
/// </summary>
/// <param name="descriptor">冲突对应的错误描述符。</param>
/// <param name="parameters">允许向调用方公开的脱敏参数字典。</param>
/// <param name="diagnosticMessage">仅供服务端日志诊断使用的内部说明。</param>
/// <param name="innerException">引起当前冲突的内部异常。</param>
public sealed class ConflictException(
    ErrorDescriptor descriptor,
    IReadOnlyDictionary<string, object?>? parameters = null,
    string? diagnosticMessage = null,
    Exception? innerException = null)
    : {{Product}}Exception(descriptor, parameters, diagnosticMessage: diagnosticMessage, innerException: innerException)
{
    /// <summary>
    /// 使用通用冲突错误码和诊断说明初始化 <see cref="ConflictException"/>。
    /// </summary>
    /// <param name="message">仅供服务端日志诊断使用的冲突说明。</param>
    public ConflictException(string message)
        : this(CommonErrors.Conflict, diagnosticMessage: message)
    {
    }
}
