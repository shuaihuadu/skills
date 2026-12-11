// Copyright (c) {{Company}}. All rights reserved.

using Microsoft.AspNetCore.Mvc;

namespace {{FullName}}.WebApi.Controllers;

/// <summary>
/// 统一 API 控制器的路由模板与模型验证基类。
/// </summary>
/// <remarks>
/// 统一提供带版本段和不带版本段的资源路由，资源名取派生控制器名称的小写形式。
/// API 版本由派生控制器所在命名空间推导。
/// 不执行认证授权，也不承载业务逻辑或公共服务依赖。
/// </remarks>
[ApiController]
[Route("api/[controller]")]
[Route("api/{version:apiVersion}/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
}
