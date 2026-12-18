// Copyright (c) {{Company}}. All rights reserved.

using Aspire.Hosting.Dotnet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

string environmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
using ConfigurationManager bootstrapConfiguration = new();
bootstrapConfiguration.SetBasePath(AppContext.BaseDirectory);
bootstrapConfiguration.AddJsonFile("appsettings.json", optional: false);
bootstrapConfiguration.AddJsonFile($"appsettings.{environmentName}.json", optional: true);
bootstrapConfiguration.AddEnvironmentVariables();
bootstrapConfiguration.AddCommandLine(args);

int dashboardPort = bootstrapConfiguration.GetRequiredSection("Ports:Dashboard").Get<int>();
int dashboardOtlpPort = bootstrapConfiguration.GetRequiredSection("Ports:DashboardOtlp").Get<int>();
int resourceServicePort = bootstrapConfiguration.GetRequiredSection("Ports:ResourceService").Get<int>();

Environment.SetEnvironmentVariable("ASPNETCORE_URLS", $"http://localhost:{dashboardPort}");
Environment.SetEnvironmentVariable("DOTNET_DASHBOARD_OTLP_ENDPOINT_URL", $"http://localhost:{dashboardOtlpPort}");
Environment.SetEnvironmentVariable("DOTNET_RESOURCE_SERVICE_ENDPOINT_URL", $"http://localhost:{resourceServicePort}");
Environment.SetEnvironmentVariable("ASPIRE_ALLOW_UNSECURED_TRANSPORT", "true");

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);
int webApiPort = builder.Configuration.GetRequiredSection("Ports:WebApi").Get<int>();

// 开发密钥由本机 User Secrets 或外部配置提供，保持跨启动稳定，不将密钥写入源码或每次重新生成。
IResourceBuilder<ParameterResource> postgresPassword = builder.AddParameter("postgres-password", secret: true);
IResourceBuilder<ParameterResource> encryptionKey = builder.AddParameter("encryption-key", secret: true);
IResourceBuilder<ParameterResource> integrityKey = builder.AddParameter("integrity-key", secret: true);

// 由开发宿主编排真实数据库与 Redis，隔离于其他项目；不使用内存替代持久化或共享状态。
IResourceBuilder<PostgresServerResource> postgres = builder.AddPostgres("postgres", password: postgresPassword)
    .WithImageTag("19.0")
    .WithDataVolume();
IResourceBuilder<PostgresDatabaseResource> database = postgres.AddDatabase("{{ProductKebab}}-db", "{{ProductSnake}}");
IResourceBuilder<RedisResource> redis = builder.AddRedis("redis")
    .WithImageTag("8.4-alpine")
    .WithDataVolume();

// 复用独立迁移进程初始化架构和种子；失败时不启动 WebApi，运行时宿主不承担 DDL。
IResourceBuilder<DotnetProjectResource> migrator = builder.AddDotnetProject(
        "{{CompanyKebab}}-{{ProductKebab}}-migrator",
        Path.Combine("..", "..", "..", "providers", "persistence", "{{FullName}}.Migrator", "{{FullName}}.Migrator.csproj"),
        options => options.ExcludeLaunchProfile = true)
    .WithReference(database, connectionName: "{{Product}}DbConnection")
    .WithEnvironment("DOTNET_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithEnvironment("{{Product}}__Providers__PersistenceProvider", "PostgreSql")
    .WithEnvironment("{{Product}}__Persistence__PostgreSql__Schema", "{{ProductSnake}}")
    .WaitFor(database);

builder.AddDotnetProject(
        "{{CompanyKebab}}-{{ProductKebab}}-webapi",
        Path.Combine("..", "..", "webapi", "{{FullName}}.WebApi", "{{FullName}}.WebApi.csproj"),
        options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(port: webApiPort)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithEnvironment("DOTNET_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithReference(database, connectionName: "{{Product}}DbConnection")
    .WithEnvironment("{{Product}}__Persistence__PostgreSql__Schema", "{{ProductSnake}}")
    .WithEnvironment("{{Product}}__Cache__Redis__ConnectionString", redis.Resource.ConnectionStringExpression)
    .WithEnvironment("{{Product}}__Queue__Redis__ConnectionString", redis.Resource.ConnectionStringExpression)
    .WithEnvironment("{{Product}}__Security__Encryption__ActiveVersion", "v1")
    .WithEnvironment("{{Product}}__Security__Encryption__MasterKey", encryptionKey)
    .WithEnvironment("{{Product}}__Security__Integrity__ActiveVersion", "v1")
    .WithEnvironment("{{Product}}__Security__Integrity__Keys__v1", integrityKey)
    // 先等待依赖健康和初始化成功，再启动 HTTP 服务。
    .WaitFor(database)
    .WaitFor(redis)
    .WaitForCompletion(migrator);

// {{#IF_WORKER}}
int workerPort = builder.Configuration.GetRequiredSection("Ports:Worker").Get<int>();
IResourceBuilder<DotnetProjectResource> worker = builder.AddDotnetProject(
        "{{CompanyKebab}}-{{ProductKebab}}-worker",
        Path.Combine("..", "..", "worker", "{{FullName}}.QueueConsumer.Worker", "{{FullName}}.QueueConsumer.Worker.csproj"),
        options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(port: workerPort)
    .WithHttpHealthCheck("/health/ready")
    .WithEnvironment("DOTNET_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithEnvironment("{{Product}}__Queue__Redis__ConnectionString", redis.Resource.ConnectionStringExpression)
    .WaitFor(redis);
// {{#IF_SAMPLE}}
worker.WithReference(database, connectionName: "{{Product}}DbConnection")
    .WithEnvironment("{{Product}}__Persistence__PostgreSql__Schema", "{{ProductSnake}}")
    .WaitFor(database)
    .WaitForCompletion(migrator);
// {{#ENDIF_SAMPLE}}
// {{#ENDIF_WORKER}}

builder.Build().Run();
