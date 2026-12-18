// Copyright (c) {{Company}}. All rights reserved.

using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Asp.Versioning.Conventions;
using {{FullName}}.WebApi;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;

// 创建 HTTP 宿主构建器，加载启动参数、环境配置和默认日志设置，作为服务注册的入口。
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// 在启动阶段检查依赖注入配置，尽早暴露生命周期误用和无法构造的服务，而不是等到请求进入后才失败。
builder.Host.UseDefaultServiceProvider(options =>
{
    // 禁止从根容器解析作用域服务，并检查单例捕获作用域依赖，避免请求间错误共享状态。
    options.ValidateScopes = true;
    // 构建容器时校验可验证的服务依赖图；不代表工厂逻辑或外部依赖连接已经验证成功。
    options.ValidateOnBuild = true;
});

// 不输出 Kestrel 的 Server 响应头，减少向客户端暴露服务器实现信息。
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// 接入 Aspire 的日志、指标、追踪、健康检查、服务发现和默认 HttpClient 弹性策略。
// 配置 OTLP 端点后才启用对应导出。
builder.AddServiceDefaults();

// 注册 Controller Actions、模型绑定、输入校验和响应格式化，使 HTTP 入口使用 MVC 管道。
builder.Services.AddApiControllers();

// 注册标准 RFC 9457 错误响应服务，附加本地化文案、错误代码和追踪标识。
// 此处只注册服务，实际处理中间件在构建应用后启用；不承担认证授权。
builder.Services.AddApiErrorHandling();

// 注册 API 版本选择规则，让不同版本的控制器契约并存，并显式拒绝不支持或相互冲突的版本请求。
builder.Services.AddApiVersioning(options =>
{
    // 在响应头报告支持和弃用的 API 版本，便于客户端识别可用契约及迁移目标。
    options.ReportApiVersions = true;
    // 使用本项目的日期版本作为默认契约，避免未指定版本时依赖隐式的框架默认值。
    options.DefaultApiVersion = new ApiVersion(new DateOnly({{ApiVersionYear}}, {{ApiVersionMonth}}, {{ApiVersionDay}}));
    // 对未携带版本的请求使用默认版本；不会自动补齐路由模板中必需的版本路径段。
    options.AssumeDefaultVersionWhenUnspecified = true;
    // 同时支持显式版本路由段、api-version 查询参数和同名请求头；路径方式需要路由声明 {version:apiVersion}。
    options.ApiVersionReader = ApiVersionReader.Combine(
        new UrlSegmentApiVersionReader(),
        new QueryStringApiVersionReader("api-version"),
        new HeaderApiVersionReader("api-version"));
    // 从控制器命名空间的版本后缀（如 {{ApiVersionNs}}）推断所属版本，统一 MVC 的版本声明约定。
}).AddMvc(options => options.Conventions.Add(new VersionByNamespaceConvention()))
    // 向 API Explorer 提供版本分组信息，供 Swagger 为各版本生成独立文档。
    .AddApiExplorer(options =>
    {
        // 文档分组采用日期名称，与对外 API 版本的表示保持一致。
        options.GroupNameFormat = "yyyy-MM-dd";
    });

// 根据实际发现的 API 版本注册 Swagger 文档元数据，避免手工维护重复的版本文档列表。
builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();

// 注册 Swagger 文档生成器，将 MVC 的接口和类型信息转换为 OpenAPI 文档。
builder.Services.AddSwaggerGen(options =>
{
    // 使用完整类型名区分不同命名空间的同名 DTO，并规范化嵌套类型名称，避免 Schema 标识冲突。
    options.CustomSchemaIds(type => type.FullName?.Replace('+', '.'));
});

// 以宿主配置创建 {{ProductDisplayName}} 服务构建器，由宿主选择并组装具体基础设施实现，业务代码不直接选择 Provider。
builder.Services.Add{{Product}}(builder.Configuration)
    // 注册持久化实现，默认使用 PostgreSQL；注册不连接数据库，也不执行架构迁移。
    .UsePersistence()
    // 注册配置选择的队列实现，默认使用 Redis，为队列消费者提供基础设施能力。
    .UseQueue()
    // 注册配置选择的缓存实现，默认使用 Redis；缓存注册本身不等于实现了全局限流、租约或熔断。
    .UseCache()
    .UseSymmetricEncryption()
    .UseDataIntegrity();
builder.Services.AddPasswordHashing();
// {{#IF_WORKER}}
builder.Services.AddHostedService<QueueProviderHostedService>();
// {{#ENDIF_WORKER}}

// 完成服务容器和 HTTP 应用的构建，后续操作负责配置请求处理管道及路由。
WebApplication app = builder.Build();

// 在错误处理之前建立请求标识和 Trace 关联，使后续日志、错误正文及响应头能够关联同一次调用。
app.UseMiddleware<RequestTraceMiddleware>();

// 先匹配路由，使后续错误处理能够读取 Controller 或 Action 声明的 Endpoint 元数据。
app.UseRouting();

// 启用请求语言协商、全局异常处理及无正文错误状态码的 ProblemDetails 转换。
app.UseApiErrorHandling();

// 按 ServiceDefaults 的约定，仅在开发环境映射 /health 和 /alive，供本地检查应用状态。
// 默认检查只有进程自检，不证明 PostgreSQL/Redis 可用。
app.MapDefaultEndpoints();

// 将 Controller Actions 映射为可访问的 HTTP 路由；注册 MVC 服务本身不会开放这些端点。
app.MapControllers();

// 仅在开发环境开放 Swagger JSON 和交互页面，避免此处将调试文档入口直接暴露到生产环境。
if (app.Environment.IsDevelopment())
{
    // 提供各版本的 OpenAPI JSON 文档，供 Swagger UI 和接口工具读取。
    app.UseSwagger();
    // 提供交互式文档页面，并从已发现的版本构建切换列表，避免界面与实际文档分组脱节。
    app.UseSwaggerUI(options =>
    {
        // 获取应用实际公开的 API 版本描述，不另外维护一套 UI 版本配置。
        IReadOnlyList<ApiVersionDescription> descriptions = app.DescribeApiVersions();
        // 将版本描述顺序反转后展示，使较新的版本排在列表前面。
        foreach (ApiVersionDescription description in descriptions.Reverse())
        {
            // 将每个版本的文档地址与其分组名称绑定，便于在 UI 中选择对应契约。
            options.SwaggerEndpoint(
                $"/swagger/{description.GroupName}/swagger.json",
                description.GroupName);
        }
    });
}

// 启动 HTTP 服务并等待宿主关闭，由宿主管理后台服务的启动、停止和资源释放。
await app.RunAsync();
