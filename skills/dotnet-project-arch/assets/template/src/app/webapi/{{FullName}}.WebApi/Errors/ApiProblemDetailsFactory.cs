// Copyright (c) {{Company}}. All rights reserved.

using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace {{FullName}}.WebApi;

/// <summary>
/// 构建符合RFC 9457 契约的本地化 <see cref="ProblemDetails"/> 响应。
/// </summary>
/// <param name="localizer">错误文案本地化器。</param>
public sealed partial class ApiProblemDetailsFactory(IErrorMessageLocalizer localizer)
{
    /// <summary>
    /// 将 <see cref="ErrorKind"/> 映射为对应的 HTTP 状态码。
    /// </summary>
    /// <param name="kind">错误语义分类。</param>
    /// <returns>HTTP 状态码。</returns>
    public static int MapStatusCode(ErrorKind kind)
    {
        return kind switch
        {
            ErrorKind.InvalidRequest => StatusCodes.Status400BadRequest,
            ErrorKind.Validation => StatusCodes.Status422UnprocessableEntity,
            ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.MethodNotAllowed => StatusCodes.Status405MethodNotAllowed,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.RateLimited => StatusCodes.Status429TooManyRequests,
            ErrorKind.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError,
        };
    }

    /// <summary>
    /// 根据 HTTP 状态码推导默认错误描述符。
    /// </summary>
    /// <param name="statusCode">HTTP 状态码。</param>
    /// <returns>默认错误描述符。</returns>
    public static ErrorDescriptor MapDefaultDescriptor(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status400BadRequest => CommonErrors.InvalidRequest,
            StatusCodes.Status401Unauthorized => CommonErrors.Unauthorized,
            StatusCodes.Status403Forbidden => CommonErrors.Forbidden,
            StatusCodes.Status404NotFound => CommonErrors.NotFound,
            StatusCodes.Status405MethodNotAllowed => CommonErrors.MethodNotAllowed,
            StatusCodes.Status409Conflict => CommonErrors.Conflict,
            StatusCodes.Status422UnprocessableEntity => CommonErrors.ValidationFailed,
            StatusCodes.Status429TooManyRequests => CommonErrors.RateLimited,
            StatusCodes.Status503ServiceUnavailable => CommonErrors.ServiceUnavailable,
            _ => statusCode >= StatusCodes.Status500InternalServerError
                ? CommonErrors.InternalError
                : CommonErrors.InvalidRequest,
        };
    }

    /// <summary>
    /// 根据核心层抛出的 <see cref="{{Product}}Exception"/> 生成本地化 <see cref="ProblemDetails"/>。
    /// </summary>
    /// <param name="httpContext">当前 HTTP 上下文。</param>
    /// <param name="exception">核心层结构化异常。</param>
    /// <returns>标准错误响应对象。</returns>
    public ProblemDetails CreateFromException(HttpContext httpContext, {{Product}}Exception exception)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        int statusCode = MapStatusCode(exception.Kind);
        ProblemDetails problem = new() { Status = statusCode };
        this.PopulateProblemDetails(
            httpContext,
            problem,
            exception.Code,
            exception.Kind,
            exception.Params,
            exception.FieldErrors);
        return problem;
    }

    /// <summary>
    /// 根据 MVC 模型绑定与注解校验结果生成结构化 <see cref="ProblemDetails"/>。
    /// </summary>
    /// <param name="httpContext">当前 HTTP 上下文。</param>
    /// <param name="modelState">MVC 模型状态字典。</param>
    /// <returns>包含本地化字段错误数组的标准 400 错误响应对象。</returns>
    public ProblemDetails CreateFromModelState(HttpContext httpContext, ModelStateDictionary modelState)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(modelState);

        List<FieldError> fieldErrors = [];
        foreach (KeyValuePair<string, ModelStateEntry> entry in modelState)
        {
            if (entry.Value.Errors.Count == 0)
            {
                continue;
            }

            string fieldName = NormalizeFieldPath(entry.Key);
            foreach (ModelError modelError in entry.Value.Errors)
            {
                fieldErrors.Add(ClassifyModelError(fieldName, modelError.ErrorMessage));
            }
        }

        ProblemDetails problem = new() { Status = StatusCodes.Status400BadRequest };
        this.PopulateProblemDetails(
            httpContext,
            problem,
            CommonErrors.InvalidRequest.Code,
            ErrorKind.InvalidRequest,
            parameters: null,
            fieldErrors: fieldErrors);
        return problem;
    }

    /// <summary>
    /// 为由框架或状态码页生成的 <see cref="ProblemDetails"/> 补齐标准错误码、本地化文案与追踪标识。
    /// </summary>
    /// <param name="httpContext">当前 HTTP 上下文。</param>
    /// <param name="problem">待补齐的 <see cref="ProblemDetails"/> 实例。</param>
    public void EnrichProblemDetails(HttpContext httpContext, ProblemDetails problem)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(problem);

        int statusCode = problem.Status ?? httpContext.Response.StatusCode;
        if (statusCode < StatusCodes.Status400BadRequest)
        {
            statusCode = StatusCodes.Status500InternalServerError;
        }

        problem.Status = statusCode;

        if (problem.Extensions.ContainsKey("code")
            && problem.Extensions.ContainsKey("requestId"))
        {
            problem.Type = null;
            if (Activity.Current is Activity existingActivity)
            {
                problem.Extensions["traceId"] = existingActivity.TraceId.ToString();
            }

            return;
        }

        ErrorDescriptor descriptor = MapDefaultDescriptor(statusCode);
        this.PopulateProblemDetails(
            httpContext,
            problem,
            descriptor.Code,
            descriptor.Kind,
            parameters: null,
            fieldErrors: null);
    }

    private void PopulateProblemDetails(
        HttpContext httpContext,
        ProblemDetails problem,
        string code,
        ErrorKind kind,
        IReadOnlyDictionary<string, object?>? parameters,
        IReadOnlyList<FieldError>? fieldErrors)
    {
        int statusCode = problem.Status ?? MapStatusCode(kind);
        bool isServerError = statusCode >= StatusCodes.Status500InternalServerError;
        string effectiveCode = isServerError && kind == ErrorKind.Unexpected
            ? CommonErrors.InternalError.Code
            : code;

        LocalizedErrorMessage localized = localizer.Localize(
            effectiveCode,
            kind,
            isServerError ? null : parameters,
            CultureInfo.CurrentUICulture);

        problem.Status = statusCode;
        problem.Type = null;
        problem.Title = localized.Title;
        problem.Detail = localized.Detail;
        problem.Extensions["code"] = effectiveCode;
        problem.Extensions["requestId"] = httpContext.TraceIdentifier;

        if (Activity.Current is Activity activity)
        {
            problem.Extensions["traceId"] = activity.TraceId.ToString();
        }

        if (!isServerError && parameters is not null && parameters.Count > 0)
        {
            problem.Extensions["params"] = parameters;
        }

        if (!isServerError && fieldErrors is not null && fieldErrors.Count > 0)
        {
            List<ApiFieldErrorResponse> localizedErrors = new(fieldErrors.Count);
            foreach (FieldError fieldError in fieldErrors)
            {
                string message = localizer.LocalizeFieldError(fieldError, CultureInfo.CurrentUICulture);
                localizedErrors.Add(new ApiFieldErrorResponse(
                    fieldError.Field,
                    fieldError.Code,
                    message,
                    fieldError.Params is { Count: > 0 } ? fieldError.Params : null));
            }

            problem.Extensions["errors"] = localizedErrors;
        }
    }

    private static string NormalizeFieldPath(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return "$";
        }

        string trimmed = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        string[] segments = trimmed.Split('.', StringSplitOptions.RemoveEmptyEntries);
        for (int index = 0; index < segments.Length; index++)
        {
            string segment = segments[index];
            if (segment.Length > 0 && char.IsUpper(segment[0]))
            {
                segments[index] = char.ToLowerInvariant(segment[0]) + segment[1..];
            }
        }

        return string.Join('.', segments);
    }

    private static FieldError ClassifyModelError(string field, string? errorMessage)
    {
        string message = errorMessage ?? string.Empty;

        if (message.Contains("required", StringComparison.OrdinalIgnoreCase)
            || message.Contains("was not supplied", StringComparison.OrdinalIgnoreCase))
        {
            return new FieldError(field, CommonErrors.ValidationRequired.Code);
        }

        Match maxLengthMatch = MaxLengthRegex().Match(message);
        Match minLengthMatch = MinLengthRegex().Match(message);
        if (maxLengthMatch.Success
            && !minLengthMatch.Success
            && int.TryParse(maxLengthMatch.Groups["max"].Value, CultureInfo.InvariantCulture, out int maxLength))
        {
            return new FieldError(
                field,
                CommonErrors.ValidationMaxLength.Code,
                new Dictionary<string, object?> { ["maxLength"] = maxLength });
        }

        if (minLengthMatch.Success
            && !maxLengthMatch.Success
            && int.TryParse(minLengthMatch.Groups["min"].Value, CultureInfo.InvariantCulture, out int minLength))
        {
            return new FieldError(
                field,
                CommonErrors.ValidationMinLength.Code,
                new Dictionary<string, object?> { ["minLength"] = minLength });
        }

        Match rangeMatch = RangeRegex().Match(message);
        if (rangeMatch.Success)
        {
            return new FieldError(
                field,
                CommonErrors.ValidationOutOfRange.Code,
                new Dictionary<string, object?>
                {
                    ["min"] = rangeMatch.Groups["min"].Value,
                    ["max"] = rangeMatch.Groups["max"].Value,
                });
        }

        return new FieldError(field, CommonErrors.ValidationInvalidFormat.Code);
    }

    [GeneratedRegex(@"maximum length of\s+'?(?<max>\d+)'?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MaxLengthRegex();

    [GeneratedRegex(@"minimum length of\s+'?(?<min>\d+)'?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MinLengthRegex();

    [GeneratedRegex(@"between\s+(?<min>-?\d+(?:\.\d+)?)\s+and\s+(?<max>-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RangeRegex();
}
