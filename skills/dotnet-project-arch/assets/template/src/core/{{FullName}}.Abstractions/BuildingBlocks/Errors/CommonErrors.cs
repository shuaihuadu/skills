// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 定义跨模块通用的通用错误码与字段校验规则码。
/// </summary>
public static class CommonErrors
{
    /// <summary>
    /// 请求格式无效、反序列化失败或缺少协议级必需参数。
    /// </summary>
    public static readonly ErrorDescriptor InvalidRequest = new("invalid_request", ErrorKind.InvalidRequest);

    /// <summary>
    /// 未登录、访问令牌无效或已过期。
    /// </summary>
    public static readonly ErrorDescriptor Unauthorized = new("unauthorized", ErrorKind.Unauthorized);

    /// <summary>
    /// 已通过认证但缺少目标操作权限。
    /// </summary>
    public static readonly ErrorDescriptor Forbidden = new("forbidden", ErrorKind.Forbidden);

    /// <summary>
    /// 目标资源不存在或当前作用域不可见。
    /// </summary>
    public static readonly ErrorDescriptor NotFound = new("not_found", ErrorKind.NotFound);

    /// <summary>
    /// 请求使用的 HTTP 方法不被目标端点支持。
    /// </summary>
    public static readonly ErrorDescriptor MethodNotAllowed = new("method_not_allowed", ErrorKind.MethodNotAllowed);

    /// <summary>
    /// 通用状态或并发冲突。
    /// </summary>
    public static readonly ErrorDescriptor Conflict = new("conflict", ErrorKind.Conflict);

    /// <summary>
    /// 请求格式合法，但未通过业务规则或字段约束校验。
    /// </summary>
    public static readonly ErrorDescriptor ValidationFailed = new("validation_failed", ErrorKind.Validation);

    /// <summary>
    /// 触发请求频率限制。
    /// </summary>
    public static readonly ErrorDescriptor RateLimited = new("rate_limited", ErrorKind.RateLimited);

    /// <summary>
    /// 必要外部依赖不可用。
    /// </summary>
    public static readonly ErrorDescriptor ServiceUnavailable = new("service_unavailable", ErrorKind.DependencyUnavailable);

    /// <summary>
    /// 未预期的服务端内部异常。
    /// </summary>
    public static readonly ErrorDescriptor InternalError = new("internal_error", ErrorKind.Unexpected);

    /// <summary>
    /// 字段为必填项但未提供或为空白。
    /// </summary>
    public static readonly ErrorDescriptor ValidationRequired = new("validation.required", ErrorKind.Validation);

    /// <summary>
    /// 字段长度超过允许上限。
    /// </summary>
    public static readonly ErrorDescriptor ValidationMaxLength = new("validation.max_length", ErrorKind.Validation);

    /// <summary>
    /// 字段长度低于允许下限。
    /// </summary>
    public static readonly ErrorDescriptor ValidationMinLength = new("validation.min_length", ErrorKind.Validation);

    /// <summary>
    /// 数值超出允许范围。
    /// </summary>
    public static readonly ErrorDescriptor ValidationOutOfRange = new("validation.out_of_range", ErrorKind.Validation);

    /// <summary>
    /// 字段格式不符合要求。
    /// </summary>
    public static readonly ErrorDescriptor ValidationInvalidFormat = new("validation.invalid_format", ErrorKind.Validation);

    /// <summary>
    /// 集合中存在不允许重复的项。
    /// </summary>
    public static readonly ErrorDescriptor ValidationDuplicateItem = new("validation.duplicate_item", ErrorKind.Validation);
}
