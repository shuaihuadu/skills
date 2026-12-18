using System.Text.Json;
using {{FullName}}.QueueConsumer.Worker;
using {{FullName}}.QueueConsumer.Worker.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace {{FullName}}.WebApi.Tests;

/// <summary>验证 Worker 外壳、就绪状态、配置与生产者生命周期。</summary>
[TestClass]
public sealed class WorkerHostTests
{
    [TestMethod]
    public async Task Worker_StartsAndAwaitsConsumerDrain()
    {
        StubConsumer consumer = new() { Drain = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        using QueueConsumerWorker worker = new(consumer, NullLogger<QueueConsumerWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        await consumer.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Task stopping = worker.StopAsync(CancellationToken.None);
        await consumer.Stopping.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.IsFalse(stopping.IsCompleted);
        }
        finally
        {
            consumer.Drain.TrySetResult();
        }
        await stopping.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(QueueConsumerStatus.Stopped, consumer.GetStatus());
    }

    [TestMethod]
    public async Task Worker_RestartsFaultedConsumer()
    {
        StubConsumer consumer = new() { FaultFirstStart = true };
        using QueueConsumerWorker worker = new(consumer, NullLogger<QueueConsumerWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            await consumer.Restarted.Task.WaitAsync(TimeSpan.FromSeconds(20));
            Assert.AreEqual(QueueConsumerStatus.Running, consumer.GetStatus());
            Assert.AreEqual(2, consumer.StartCount);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [TestMethod]
    [DataRow(QueueConsumerStatus.Stopped)]
    [DataRow(QueueConsumerStatus.Starting)]
    [DataRow(QueueConsumerStatus.Running)]
    [DataRow(QueueConsumerStatus.Stopping)]
    [DataRow(QueueConsumerStatus.Faulted)]
    public async Task HealthCheck_OnlyRunningIsHealthy(QueueConsumerStatus status)
    {
        QueueConsumerHealthCheck health = new(new StubConsumer { Status = status });
        HealthCheckResult result = await health.CheckHealthAsync(new HealthCheckContext());
        Assert.AreEqual(status == QueueConsumerStatus.Running ? HealthStatus.Healthy : HealthStatus.Unhealthy, result.Status);
    }

    [TestMethod]
    public async Task ApiProducer_StartsAndStopsItsOwnQueueInstance()
    {
        QueueConsumerWorkerTests.InMemoryQueueProvider<QueueMessage> queue = new();
        QueueProviderHostedService producer = new(queue);
        await producer.StartAsync();
        Assert.AreEqual(1, queue.StartCount);
        Assert.AreEqual(0, queue.StopCount);
        await producer.StopAsync();
        Assert.AreEqual(1, queue.StopCount);
    }

    [TestMethod]
    [DataRow("duplicate")]
    [DataRow("dead-letter")]
    [DataRow("batch")]
    [DataRow("concurrency")]
    [DataRow("delay")]
    public void ConsumerOptions_InvalidValuesAreRejected(string scenario)
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddQueueConsumerServices(new ConfigurationBuilder().Build());
        services.Configure<QueueConsumerOptions>(options =>
        {
            switch (scenario)
            {
                case "duplicate": options.QueueNames = ["same", "same"]; break;
                case "dead-letter": options.QueueNames = [options.DeadLetterQueueName]; break;
                case "batch": options.MaxBatchSize = 501; break;
                case "concurrency": options.MaxConcurrentProcessing = 0; break;
                case "delay": options.ErrorDelay = TimeSpan.Zero; break;
            }
        });
        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.ThrowsExactly<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<QueueConsumerOptions>>().Value);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("application-tasks")]
    [DataRow("custom-tasks")]
    public void ConsumerOptions_JsonQueueNamesReplaceDefaults(string? queueName)
    {
        Dictionary<string, object> settings = [];
        if (queueName is not null)
        {
            settings["{{Product}}"] = new { QueueConsumer = new { QueueNames = new[] { queueName } } };
        }
        using MemoryStream json = new(JsonSerializer.SerializeToUtf8Bytes(settings));
        IConfiguration configuration = new ConfigurationBuilder().AddJsonStream(json).Build();
        ServiceCollection services = new();
        services.AddQueueConsumerServices(configuration);
        using ServiceProvider provider = services.BuildServiceProvider();

        QueueConsumerOptions options = provider.GetRequiredService<IOptions<QueueConsumerOptions>>().Value;

        CollectionAssert.AreEqual(new[] { queueName ?? QueueConsumerOptions.ApplicationQueue }, options.QueueNames);
    }

    private sealed class StubConsumer : IQueueConsumerService
    {
        public QueueConsumerStatus Status { get; set; } = QueueConsumerStatus.Stopped;
        public bool FaultFirstStart { get; init; }
        public TaskCompletionSource? Drain { get; init; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Stopping { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Restarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int StartCount;

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            this.StartCount++;
            this.Status = this.FaultFirstStart && this.StartCount == 1 ? QueueConsumerStatus.Faulted : QueueConsumerStatus.Running;
            this.Started.TrySetResult();
            if (this.StartCount > 1) this.Restarted.TrySetResult();
            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            this.Stopping.TrySetResult();
            if (this.Drain is not null) await this.Drain.Task.WaitAsync(cancellationToken);
            this.Status = QueueConsumerStatus.Stopped;
        }

        public QueueConsumerStatus GetStatus() => this.Status;
    }
}
