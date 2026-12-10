// Copyright (c) {{Company}}. All rights reserved.

using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace {{FullName}}.WebApi;

/// <summary>
/// 注册和组装 HTTP API 的路由约定、请求本地化与标准 RFC 9457 错误响应。
/// </summary>
public static class ApiExtensions
{
    /// <summary>
    /// 注册 Controller Actions，并将特性路由中的控制器和 Action 名称 token 转为小写。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>MVC 构建器。</returns>
    public static IMvcBuilder AddApiControllers(this IServiceCollection services)
    {
        return services.AddControllers(options =>
            options.Conventions.Add(new RouteTokenTransformerConvention(new LowercaseRouteTokenTransformer())));
    }

    /// <summary>
    /// 注册多语言本地化、统一异常处理、模型校验转换与 ProblemDetails 服务。
    /// </summary>
    /// <param name="services">服务集合。</param>
    /// <returns>服务集合。</returns>
    internal static IServiceCollection AddApiErrorHandling(this IServiceCollection services)
    {
        services.AddSingleton<IErrorMessageLocalizer, ResxErrorMessageLocalizer>();
        services.AddSingleton<ApiProblemDetailsFactory>();
        services.AddExceptionHandler<ApiExceptionHandler>();

        services.Configure<RequestLocalizationOptions>(options =>
        {
            CultureInfo[] supportedCultures =
            [
                new CultureInfo("zh-CN"),
                new CultureInfo("en-US"),
            ];
            options.DefaultRequestCulture = new RequestCulture(ResxErrorMessageLocalizer.DefaultCultureName);
            options.SupportedCultures = supportedCultures;
            options.SupportedUICultures = supportedCultures;
            options.FallBackToParentCultures = true;
            options.FallBackToParentUICultures = true;
            options.RequestCultureProviders = [new AcceptLanguageCultureProvider()];
        });

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = actionContext =>
            {
                ApiProblemDetailsFactory factory = actionContext.HttpContext.RequestServices
                    .GetRequiredService<ApiProblemDetailsFactory>();
                ProblemDetails problem = factory.CreateFromModelState(actionContext.HttpContext, actionContext.ModelState);
                ObjectResult result = new(problem)
                {
                    StatusCode = problem.Status ?? StatusCodes.Status400BadRequest,
                };
                result.ContentTypes.Add("application/problem+json");
                return result;
            };
        });

        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                ApiProblemDetailsFactory factory = context.HttpContext.RequestServices
                    .GetRequiredService<ApiProblemDetailsFactory>();
                factory.EnrichProblemDetails(context.HttpContext, context.ProblemDetails);
            };
        });
        return services;
    }

    /// <summary>
    /// 启用请求语言协商、未捕获异常处理和无正文错误状态码的 ProblemDetails 响应转换。
    /// </summary>
    /// <param name="app">HTTP 应用。</param>
    /// <returns>HTTP 应用。</returns>
    public static WebApplication UseApiErrorHandling(this WebApplication app)
    {
        app.UseRequestLocalization();
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        return app;
    }
}
