// Copyright (c) {{Company}}. All rights reserved.

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace {{FullName}}.WebApi.Tests.Controllers.{{ApiVersionNs}};

/// <summary>
/// 验证 API 的 MVC 输入校验与错误响应。
/// </summary>
[ApiController]
[Route("api/probe")]
[Route("api/{version:apiVersion}/probe")]
public sealed class ErrorProbeController : ControllerBase
{
    /// <summary>
    /// 接收必须提供的整数参数。
    /// </summary>
    /// <param name="count">测试输入。</param>
    /// <returns>成功响应。</returns>
    [HttpGet]
    public IActionResult Get([FromQuery, BindRequired] int count)
    {
        return this.Ok(count);
    }

    /// <summary>
    /// 返回不存在的资源结果。
    /// </summary>
    /// <returns>未找到响应。</returns>
    [HttpGet("missing")]
    public IActionResult GetMissing()
    {
        return this.NotFound();
    }
}
