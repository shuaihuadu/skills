// Copyright (c) {{Company}}. All rights reserved.

using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace {{FullName}}.WebApi;

/// <summary>
/// 为已发现的 API 版本配置独立的 Swagger 文档。
/// </summary>
/// <param name="provider">API 版本描述提供者。</param>
public sealed class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    : IConfigureOptions<SwaggerGenOptions>
{
    /// <inheritdoc />
    public void Configure(SwaggerGenOptions options)
    {
        foreach (ApiVersionDescription description in provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, new OpenApiInfo
            {
                Title = "{{ProductDisplayName}} API",
                Version = description.ApiVersion.ToString(),
                Description = description.IsDeprecated ? "此 API 版本已弃用。" : null
            });
        }
    }
}
