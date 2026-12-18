namespace {{FullName}}.WebApi.Tests;

/// <summary>验证共享业务契约的规范化、映射与冲突语义。</summary>
[TestClass]
public sealed class SampleServiceTests
{
    /// <summary>验证服务使用抽象层契约并返回规范化后的数据。</summary>
    [TestMethod]
    public async Task CreateAsync_WhenValid_ReturnsNormalizedResponse()
    {
        StubRepository repository = new();
        ISampleService service = new SampleService(repository);

        SampleResponse response = await service.CreateAsync(new SampleCreateRequest
        {
            Code = " sample-1 ", Name = " Sample ", Description = " description ",
        }).ConfigureAwait(false);

        Assert.AreEqual("sample-1", response.Code);
        Assert.AreEqual("Sample", response.Name);
        Assert.AreEqual("description", response.Description);
        Assert.AreEqual("Active", response.Status);
        Assert.AreEqual(repository.Saved!.Id, response.Id);
        Assert.AreEqual(typeof(ISampleService).Assembly, typeof(SampleCreateRequest).Assembly);
        Assert.AreEqual(typeof(ISampleService).Assembly, typeof(SampleResponse).Assembly);
    }

    /// <summary>验证更新仍保留不可修改的领域字段。</summary>
    [TestMethod]
    public async Task UpdateAsync_WhenValid_PreservesIdentityAndCreationTime()
    {
        StubRepository repository = new();
        ISampleService service = new SampleService(repository);
        SampleResponse created = await service.CreateAsync(new SampleCreateRequest { Code = "sample-1", Name = "Original" }).ConfigureAwait(false);

        SampleResponse updated = await service.UpdateAsync(created.Id, new SampleUpdateRequest
        {
            Name = " Updated ", Description = " ", Status = SampleStatus.Disabled,
        }).ConfigureAwait(false);

        Assert.AreEqual(created.Id, updated.Id);
        Assert.AreEqual(created.Code, updated.Code);
        Assert.AreEqual(created.CreatedTime, updated.CreatedTime);
        Assert.AreEqual("Updated", updated.Name);
        Assert.IsNull(updated.Description);
        Assert.AreEqual("Disabled", updated.Status);
    }

    /// <summary>验证重复编码仍由服务层拒绝。</summary>
    [TestMethod]
    public async Task CreateAsync_WhenCodeExists_ThrowsConflict()
    {
        StubRepository repository = new();
        ISampleService service = new SampleService(repository);
        SampleCreateRequest request = new() { Code = "sample-1", Name = "Sample" };
        await service.CreateAsync(request).ConfigureAwait(false);

        await Assert.ThrowsExactlyAsync<ConflictException>(() => service.CreateAsync(request)).ConfigureAwait(false);
    }

    /// <summary>验证响应映射保留分页信息。</summary>
    [TestMethod]
    public async Task GetPagedListAsync_WhenPopulated_PreservesMetadata()
    {
        StubRepository repository = new();
        ISampleService service = new SampleService(repository);
        SampleResponse created = await service.CreateAsync(new SampleCreateRequest { Code = "sample-1", Name = "Sample" }).ConfigureAwait(false);

        PagedResult<SampleResponse> result = await service.GetPagedListAsync(pageNumber: 2, pageSize: 5).ConfigureAwait(false);

        Assert.AreEqual(2, result.PageNumber);
        Assert.AreEqual(5, result.PageSize);
        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual(created, result.Items.Single());
    }

// {{#IF_WORKER}}
    [TestMethod]
    public async Task QueueUpdateAsync_ProcessesPartialBatch_AndReplayDoesNotModifyAgain()
    {
        StubRepository repository = new();
        ISampleService service = new SampleService(repository);
        SampleResponse created = await service.CreateAsync(new SampleCreateRequest { Code = "sample-queue", Name = "Original" });
        QueueConsumerWorkerTests.InMemoryQueueProvider<QueueMessage> queue = new();
        ISampleQueueService producer = new SampleQueueService(service, queue);
        await producer.QueueUpdateAsync(created.Id, new SampleUpdateRequest { Name = "Updated", Status = SampleStatus.Disabled });
        QueueMessage message = queue.Snapshot(QueueConsumerOptions.ApplicationQueue).Single();
        Assert.AreEqual("Original", repository.Saved!.Name);
        SampleUpdateMessageHandler handler = new(service, Microsoft.Extensions.Logging.Abstractions.NullLogger<SampleUpdateMessageHandler>.Instance);
        QueueMessage malformed = message with { Id = Guid.NewBusinessId(), PayloadJson = "{" };

        IReadOnlyList<QueueMessage> failed = await handler.HandleBatchAsync([message, malformed]);

        Assert.AreEqual(malformed.Id, failed.Single().Id);
        Assert.AreEqual("Updated", repository.Saved!.Name);
        Assert.AreEqual(SampleStatus.Disabled, repository.Saved.Status);
        Sample saved = repository.Saved;
        Assert.AreEqual(0, (await handler.HandleBatchAsync([message])).Count);
        Assert.AreEqual(saved, repository.Saved);
    }

    [TestMethod]
    public async Task QueueUpdateAsync_WhenEnqueueFails_PropagatesFailure()
    {
        ISampleService service = new SampleService(new StubRepository());
        SampleResponse created = await service.CreateAsync(new SampleCreateRequest { Code = "sample-queue", Name = "Original" });
        QueueConsumerWorkerTests.InMemoryQueueProvider<QueueMessage> queue = new() { FailOnEnqueue = true };
        ISampleQueueService producer = new SampleQueueService(service, queue);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => producer.QueueUpdateAsync(created.Id,
            new SampleUpdateRequest { Name = "Updated" }));
    }
// {{#ENDIF_WORKER}}

    private sealed class StubRepository : ISampleRepository
    {
        public Sample? Saved { get; private set; }

        public Task<Sample?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(this.Saved?.Id == id ? this.Saved : null);

        public Task<bool> ExistsByCodeAsync(string code, string? excludeId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(this.Saved is Sample sample && sample.Code == code && sample.Id != excludeId);

        public Task<PagedResult<Sample>> GetPagedListAsync(string? keyword = null, SampleStatus? status = null,
            int pageNumber = 1, int pageSize = Constants.PageSize, CancellationToken cancellationToken = default)
        {
            Sample[] items = this.Saved is Sample sample ? [sample] : [];
            return Task.FromResult(new PagedResult<Sample>(items, items.Length, pageNumber, pageSize));
        }

        public Task<Sample> AddAsync(Sample sample, CancellationToken cancellationToken = default)
        {
            this.Saved = sample;
            return Task.FromResult(sample);
        }

        public Task<Sample?> UpdateAsync(Sample sample, CancellationToken cancellationToken = default)
        {
            this.Saved = sample;
            return Task.FromResult<Sample?>(sample);
        }

        public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
