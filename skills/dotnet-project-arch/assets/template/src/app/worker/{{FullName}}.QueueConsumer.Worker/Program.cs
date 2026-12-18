// Copyright (c) {{Company}}. All rights reserved.

using {{FullName}};
using {{FullName}}.QueueConsumer.Worker;
using {{FullName}}.QueueConsumer.Worker.HealthChecks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

if (args is ["--health-check"])
{
    using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using HttpResponseMessage response = await client.GetAsync("http://127.0.0.1:8080/health/ready");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
    {
        Environment.ExitCode = 1;
    }
    return;
}

// 使用 WebApplication.CreateSlimBuilder 兼顾后台队列消费与 Kubernetes 健康探针（/health/live、/health/ready）。
WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);

builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
    builder.Configuration.AddEnvironmentVariables();
}

builder.AddServiceDefaults();

// 组装核心业务、队列消费器与基础设施 Provider（仅代码层面向 Abstractions 编程）。
builder.Services.Add{{Product}}(builder.Configuration)
// {{#IF_SAMPLE}}
    .UsePersistence()
// {{#ENDIF_SAMPLE}}
    .UseQueue();

builder.Services.AddQueueConsumerServices(builder.Configuration);

builder.Services.AddHostedService<QueueConsumerWorker>();

builder.Services.AddHealthChecks()
// {{#IF_SAMPLE}}
    .AddCheck<WorkerDatabaseHealthCheck>("database", tags: ["ready"])
// {{#ENDIF_SAMPLE}}
    .AddCheck<QueueConsumerHealthCheck>("queue_consumer", tags: ["ready"]);

WebApplication app = builder.Build();

app.MapDefaultEndpoints();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("live"),
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
});

await app.RunAsync();
