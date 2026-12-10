// Copyright (c) {{Company}}. All rights reserved.

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace {{FullName}}.WebApi;

/// <summary>
/// 统一处理 HTTP 请求未捕获异常，按错误分类记录分级日志并输出本地化 RFC 9457 响应。
/// </summary>
/// <param name="problemDetailsFactory">标准错误响应工厂。</param>
/// <param name="problemDetailsService">ASP.NET Core ProblemDetails 写入服务。</param>
/// <param name="logger">日志记录器。</param>
public sealed class ApiExceptionHandler(
    ApiProblemDetailsFactory problemDetailsFactory,
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken = default)
    {
        if (httpContext.Response.HasStarted)
        {
            logger.LogWarning(
                exception,
                "API response already started; unable to write ProblemDetails. RequestId={RequestId}",
                httpContext.TraceIdentifier);
            return false;
        }

        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug(
                "API request cancelled by client. RequestId={RequestId}",
                httpContext.TraceIdentifier);
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        ProblemDetails problem;
        if (exception is {{Product}}Exception appException)
        {
            problem = problemDetailsFactory.CreateFromException(httpContext, appException);
            LogApplicationException(logger, httpContext, appException, problem.Status ?? StatusCodes.Status500InternalServerError);
        }
        else
        {
            logger.LogError(
                exception,
                "Unhandled exception while processing API request. RequestId={RequestId}",
                httpContext.TraceIdentifier);
            problem = new ProblemDetails { Status = StatusCodes.Status500InternalServerError };
            problemDetailsFactory.EnrichProblemDetails(httpContext, problem);
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
        return true;
    }

    private static void LogApplicationException(
        ILogger<ApiExceptionHandler> logger,
        HttpContext httpContext,
        {{Product}}Exception exception,
        int statusCode)
    {
        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogWarning(
                exception,
                "API failed with server error. ErrorCode={ErrorCode} StatusCode={StatusCode} RequestId={RequestId}",
                exception.Code,
                statusCode,
                httpContext.TraceIdentifier);
            return;
        }

        logger.LogInformation(
            "API rejected request. ErrorCode={ErrorCode} StatusCode={StatusCode} RequestId={RequestId}",
            exception.Code,
            statusCode,
            httpContext.TraceIdentifier);
    }
}
