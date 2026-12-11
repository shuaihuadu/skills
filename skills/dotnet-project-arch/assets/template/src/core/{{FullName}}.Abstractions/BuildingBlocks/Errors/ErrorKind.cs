// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 表示通用业务与系统错误的语义分类，用于解耦核心层与 HTTP 状态码映射。
/// </summary>
public enum ErrorKind
{
    /// <summary>
    /// 请求格式无效、反序列化失败或缺少协议级必需参数。
    /// </summary>
    InvalidRequest,

    /// <summary>
    /// 请求格式合法，但未通过业务规则或字段约束校验。
    /// </summary>
    Validation,

    /// <summary>
    /// 缺少有效身份凭据或登录状态已失效。
    /// </summary>
    Unauthorized,

    /// <summary>
    /// 已通过身份认证，但缺少执行目标操作的权限。
    /// </summary>
    Forbidden,

    /// <summary>
    /// 目标资源不存在或当前作用域不可见。
    /// </summary>
    NotFound,

    /// <summary>
    /// 请求使用的操作方法不被支持。
    /// </summary>
    MethodNotAllowed,

    /// <summary>
    /// 操作与当前资源状态或唯一性约束冲突。
    /// </summary>
    Conflict,

    /// <summary>
    /// 触发请求频率限制。
    /// </summary>
    RateLimited,

    /// <summary>
    /// 必要外部依赖不可用，无法完成请求。
    /// </summary>
    DependencyUnavailable,

    /// <summary>
    /// 未预期的服务端内部异常。
    /// </summary>
    Unexpected,
}
