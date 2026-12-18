// Copyright (c) {{Company}}. All rights reserved.

using {{FullName}};
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace {{FullName}}.QueueConsumer.Worker.HealthChecks;

/// <summary>
/// 检查 Worker 访问 PostgreSQL 数据库是否就绪。
/// </summary>
public sealed class WorkerDatabaseHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ISampleService>()
                .GetPagedListAsync(pageSize: 1, cancellationToken: cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy("Sample database is readable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Worker database readiness check failed.", ex);
        }
    }
}
