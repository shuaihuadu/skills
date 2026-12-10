// Copyright (c) {{Company}}. All rights reserved.

using System.Net;
using System.Text.Json;
using Asp.Versioning;
using Asp.Versioning.Conventions;
using {{FullName}}.WebApi.Tests.Controllers.{{ApiVersionNs}};
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace {{FullName}}.WebApi.Tests;

[TestClass]
public sealed class ApiExtensionsTests
{
    [TestMethod]
    [DataRow("GET", "/api/probe/missing?api-version={{ApiVersionDate}}", 404, "not_found")]
    [DataRow("GET", "/api/throw", 500, "internal_error")]
    [DataRow("GET", "/api/not-found", 404, "not_found")]
    [DataRow("GET", "/api/conflict", 409, "conflict")]
    [DataRow("GET", "/api/unmatched-route", 404, "not_found")]
    [DataRow("POST", "/api/read-only", 405, "method_not_allowed")]
    [DataRow("GET", "/api/probe?count=invalid&api-version={{ApiVersionDate}}", 400, "invalid_request")]
    [DataRow("GET", "/api/probe?api-version={{ApiVersionDate}}", 400, "invalid_request")]
    public async Task ErrorResponse_ApiRequest_ReturnsCorrelatedProblemDetails(
        string method, string path, int status, string code)
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
        using HttpRequestMessage request = new(new HttpMethod(method), path);
        request.Headers.Accept.ParseAdd("application/json");

        // Act
        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement problem = document.RootElement;

        // Assert
        Assert.AreEqual(status, (int)response.StatusCode);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual(status, problem.GetProperty("status").GetInt32());
        Assert.AreEqual(code, problem.GetProperty("code").GetString());
        Assert.AreEqual(response.Headers.GetValues("X-Request-Id").Single(), problem.GetProperty("requestId").GetString());
        Assert.AreEqual(response.Headers.GetValues("X-Trace-Id").Single(), problem.GetProperty("traceId").GetString());
        Assert.IsFalse(response.Headers.Contains("Server"));
        Assert.IsFalse(body.Contains("sensitive-test-detail", StringComparison.Ordinal));
        Assert.IsFalse(problem.TryGetProperty("type", out _));
        Assert.IsFalse(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(problem.GetProperty("detail").GetString()));
        if (status == 400)
        {
            JsonElement errors = problem.GetProperty("errors");
            Assert.AreEqual(JsonValueKind.Array, errors.ValueKind);
            Assert.IsTrue(errors.EnumerateArray().Any(item =>
                item.GetProperty("field").GetString() == "count"
                && !string.IsNullOrWhiteSpace(item.GetProperty("code").GetString())
                && !string.IsNullOrWhiteSpace(item.GetProperty("message").GetString())));
        }
    }

    [TestMethod]
    [DataRow(null, "未找到请求的资源")]
    [DataRow("zh-CN", "未找到请求的资源")]
    [DataRow("zh-Hans", "未找到请求的资源")]
    [DataRow("en-US", "Resource not found")]
    [DataRow("en", "Resource not found")]
    [DataRow("en-GB,en;q=0.9", "Resource not found")]
    [DataRow("fr-FR", "未找到请求的资源")]
    public async Task ErrorResponse_AcceptLanguage_ReturnsLocalizedTitleAndDetail(
        string? acceptLanguage, string expectedTitle)
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/not-found");
        if (acceptLanguage is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        }

        // Act
        using HttpResponseMessage response = await client.SendAsync(request);
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement problem = document.RootElement;

        // Assert
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.AreEqual("not_found", problem.GetProperty("code").GetString());
        Assert.AreEqual(expectedTitle, problem.GetProperty("title").GetString());
        Assert.IsFalse(string.IsNullOrWhiteSpace(problem.GetProperty("detail").GetString()));
    }

    [TestMethod]
    public async Task RequestTrace_ClientSuppliedIdentifiers_GeneratesIndependentRequestId()
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
        client.DefaultRequestHeaders.Add("X-Request-Id", "untrusted-request-id");
        client.DefaultRequestHeaders.Add("X-Trace-Id", "untrusted-trace-id");

        // Act
        using HttpResponseMessage first = await client.GetAsync("/api/read-only");
        using HttpResponseMessage second = await client.GetAsync("/api/read-only");
        string requestId = first.Headers.GetValues("X-Request-Id").Single();

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        StringAssert.Matches(requestId, new System.Text.RegularExpressions.Regex(
            "^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$"));
        Assert.AreNotEqual(requestId, second.Headers.GetValues("X-Request-Id").Single());
        Assert.AreNotEqual("untrusted-trace-id", first.Headers.GetValues("X-Trace-Id").Single());
    }

    [TestMethod]
    public async Task ErrorResponse_ExplicitJsonErrorBody_PreservesOriginalBody()
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };

        // Act
        using HttpResponseMessage response = await client.GetAsync("/api/custom-error");
        string body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual("{\"error\":\"custom_error\"}", body);
    }

    [TestMethod]
    public async Task ErrorResponse_AfterResponseStarts_DoesNotRewriteBody()
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };

        // Act
        using HttpResponseMessage response = await client.GetAsync("/api/started");
        string body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("hello", body);
        Assert.IsTrue(response.Headers.Contains("X-Request-Id"));
    }

    [TestMethod]
    [DataRow("/api/probe?count=1&api-version={{ApiVersionDate}}", null, 200)]
    [DataRow("/api/probe?count=1", null, 200)]
    [DataRow("/api/probe?count=1", "{{ApiVersionDate}}", 200)]
    [DataRow("/api/{{ApiVersionDate}}/probe?count=1", null, 200)]
    [DataRow("/api/probe?count=1&api-version={{ApiVersionDate}}", "{{ApiVersionDate}}", 200)]
    [DataRow("/api/probe?count=1&api-version=invalid", null, 400)]
    [DataRow("/api/probe?count=1&api-version=2099-01-01", null, 400)]
    [DataRow("/api/probe?count=1", "2099-01-01", 400)]
    [DataRow("/api/2099-01-01/probe?count=1", null, 404)]
    [DataRow("/api/probe?count=1&api-version={{ApiVersionDate}}", "2099-01-01", 400)]
    [DataRow("/api/{{ApiVersionDate}}/probe?count=1&api-version=2099-01-01", null, 400)]
    public async Task ApiVersion_MultipleReaders_UsesDefaultOrExplicitSupportedVersion(
        string path, string? headerVersion, int status)
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
        if (headerVersion is not null)
        {
            client.DefaultRequestHeaders.Add("api-version", headerVersion);
        }

        // Act
        using HttpResponseMessage response = await client.GetAsync(path);

        // Assert
        Assert.AreEqual(status, (int)response.StatusCode);
        if (status == 200)
        {
            Assert.AreEqual("1", await response.Content.ReadAsStringAsync());
            Assert.AreEqual("{{ApiVersionDate}}", response.Headers.GetValues("api-supported-versions").Single());
        }
    }

    [TestMethod]
    public async Task Swagger_Api_UsesOptionalQueryAndHeaderAndRequiredPathVersion()
    {
        // Arrange
        await using WebApplication app = await CreateApplicationAsync();
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };

        // Act
        using HttpResponseMessage response = await client.GetAsync("/swagger/{{ApiVersionDate}}/swagger.json");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        JsonElement paths = document.RootElement.GetProperty("paths");
        JsonElement operation = paths.GetProperty("/api/probe").GetProperty("get");
        JsonElement versionParameter = operation.GetProperty("parameters").EnumerateArray()
            .Single(parameter => parameter.GetProperty("name").GetString() == "api-version"
                && parameter.GetProperty("in").GetString() == "query");
        Assert.AreEqual("query", versionParameter.GetProperty("in").GetString());
        Assert.IsFalse(versionParameter.TryGetProperty("required", out JsonElement queryRequired)
            && queryRequired.GetBoolean());
        JsonElement headerParameter = operation.GetProperty("parameters").EnumerateArray()
            .Single(parameter => parameter.GetProperty("name").GetString() == "api-version"
                && parameter.GetProperty("in").GetString() == "header");
        Assert.IsFalse(headerParameter.TryGetProperty("required", out JsonElement headerRequired)
            && headerRequired.GetBoolean());
        JsonElement pathOperation = paths.GetProperty("/api/{version}/probe").GetProperty("get");
        JsonElement pathParameter = pathOperation.GetProperty("parameters").EnumerateArray()
            .Single(parameter => parameter.GetProperty("in").GetString() == "path");
        Assert.IsTrue(pathParameter.GetProperty("required").GetBoolean());
    }

    internal static async Task<WebApplication> CreateApplicationAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.AddServiceDefaults();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
        builder.Services.AddApiControllers().AddApplicationPart(typeof(ErrorProbeController).Assembly);
        builder.Services.AddApiErrorHandling();
        builder.Services.AddApiVersioning(options =>
        {
            options.ReportApiVersions = true;
            options.DefaultApiVersion = new ApiVersion(new DateOnly({{ApiVersionYear}}, {{ApiVersionMonth}}, {{ApiVersionDay}}));
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ApiVersionReader = ApiVersionReader.Combine(
                new UrlSegmentApiVersionReader(),
                new QueryStringApiVersionReader("api-version"),
                new HeaderApiVersionReader("api-version"));
        }).AddMvc(options => options.Conventions.Add(new VersionByNamespaceConvention()))
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "yyyy-MM-dd";
                options.SubstituteApiVersionInUrl = false;
            });
        builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
        builder.Services.AddSwaggerGen();
        WebApplication app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseMiddleware<RequestTraceMiddleware>();
        app.UseRouting();
        app.UseApiErrorHandling();
        app.MapControllers();
        app.UseSwagger();
        app.MapGet("/api/read-only", () => Results.Ok());
        app.MapGet("/api/throw", () => ThrowError());
        app.MapGet("/api/not-found", () => Results.NotFound());
        app.MapGet("/api/conflict", () => ThrowConflict());
        app.MapGet("/api/custom-error", () => Results.Json(new { error = "custom_error" }, statusCode: 400));
        app.MapGet("/api/started", async context =>
        {
            context.Response.ContentLength = 5;
            await context.Response.WriteAsync("hello", context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            throw new InvalidOperationException("sensitive-test-detail");
        });
        await app.StartAsync();
        return app;
    }

    private static string ThrowError()
    {
        throw new InvalidOperationException("sensitive-test-detail");
    }

    private static string ThrowConflict()
    {
        throw new ConflictException("业务操作与当前资源状态冲突。");
    }
}
