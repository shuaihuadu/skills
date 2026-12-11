// Copyright (c) {{Company}}. All rights reserved.

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
builder.Services.Add{{Product}}(builder.Configuration).UsePersistence();
builder.Services.AddDbMigrationExecutor();
// 如种子数据需要签名或密码哈希，可按需取消注释并注册对应种子贡献者：
// builder.Services.AddSingleton<IDataIntegrityProvider, HmacSha256IntegrityProvider>();
// builder.Services.AddPasswordHashing();
// builder.Services.AddScoped<IDatabaseSeedDataContributor, YourSeedDataContributor>();
builder.Services.AddSingleton<MigratorExitCode>();
builder.Services.AddHostedService<MigratorWorker>();

using IHost host = builder.Build();
MigratorExitCode exitCode = host.Services.GetRequiredService<MigratorExitCode>();

await host.RunAsync().ConfigureAwait(false);

return exitCode.Value;
