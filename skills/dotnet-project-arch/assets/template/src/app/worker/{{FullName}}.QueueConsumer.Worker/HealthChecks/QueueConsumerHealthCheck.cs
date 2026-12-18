// Copyright (c) {{Company}}. All rights reserved.

using {{FullName}};
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace {{FullName}}.QueueConsumer.Worker.HealthChecks;

/// <summary>
/// 检查通用异步队列消费服务是否处于正常运行状态。
/// </summary>
public sealed class QueueConsumerHealthCheck(IQueueConsumerService queueConsumerService) : IHealthCheck
{
    /// <inheritdoc />
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        QueueConsumerStatus status = queueConsumerService.GetStatus();
        return status == QueueConsumerStatus.Running
            ? Task.FromResult(HealthCheckResult.Healthy("QueueConsumerService is running."))
            : Task.FromResult(HealthCheckResult.Unhealthy($"QueueConsumerService status is '{status}'."));
    }
}
