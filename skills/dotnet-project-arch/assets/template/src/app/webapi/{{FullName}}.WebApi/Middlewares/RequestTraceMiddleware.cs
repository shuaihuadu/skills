// Copyright (c) {{Company}}. All rights reserved.

using System.Diagnostics;

namespace {{FullName}}.WebApi;

/// <summary>
/// 为 HTTP 请求生成独立标识，并输出请求及链路追踪响应头。
/// </summary>
/// <param name="next">后续请求处理程序。</param>
public sealed class RequestTraceMiddleware(RequestDelegate next)
{
    /// <summary>
    /// 固定当前请求标识，在响应提交前写入追踪响应头。
    /// </summary>
    /// <param name="context">HTTP 上下文。</param>
    /// <returns>请求处理任务。</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        context.TraceIdentifier = Guid.NewBusinessId();
        string requestId = context.TraceIdentifier;
        string? traceId = Activity.Current?.TraceId.ToString();
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Request-Id"] = requestId;
            if (traceId is not null)
            {
                context.Response.Headers["X-Trace-Id"] = traceId;
            }

            return Task.CompletedTask;
        });

        await next(context);
    }
}
