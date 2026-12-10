namespace {{FullName}}.Persistence.EntityFramework.Tests;

[TestClass]
public sealed class DbContextExtensionsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task UpsertAsync_WhenSynchronizingScope_TracksChangesWithoutSaving()
    {
        // Arrange
        using SqliteConnection connection = ExtensionsTestDbContext.OpenDatabase(
            new() { Id = "update", TenantId = "scope", Name = "before", Creator = "original" },
            new() { Id = "delete", TenantId = "scope" },
            new() { Id = "keep", TenantId = "other" });
        using ExtensionsTestDbContext context = new(connection);
        ExtensionsTestEntity[] incoming =
        [
            new() { Id = "update", TenantId = "ignored", Name = "after", Creator = "ignored" },
            new() { Id = "add", TenantId = "scope" },
        ];

        // Act
        UpsertResult<string> result = await context.UpsertAsync(incoming,
            entity => entity.TenantId == "scope", entity => entity.Id,
            cancellationToken: this.TestContext.CancellationToken);

        // Assert
        Assert.IsTrue(result.HasChanges);
        CollectionAssert.AreEquivalent(new[] { "add" }, result.AddedKeys.ToArray());
        CollectionAssert.AreEquivalent(new[] { "update" }, result.UpdatedKeys.ToArray());
        CollectionAssert.AreEquivalent(new[] { "delete" }, result.DeletedKeys.ToArray());
        using ExtensionsTestDbContext reader = new(connection);
        Assert.AreEqual("before", reader.Set<ExtensionsTestEntity>().Single(entity => entity.Id == "update").Name);
        Assert.IsTrue(reader.Set<ExtensionsTestEntity>().Any(entity => entity.Id == "delete"));
        Assert.IsFalse(reader.Set<ExtensionsTestEntity>().Any(entity => entity.Id == "add"));

        await context.SaveChangesAsync(this.TestContext.CancellationToken);
        ExtensionsTestEntity[] stored = reader.Set<ExtensionsTestEntity>().OrderBy(entity => entity.Id).ToArray();
        CollectionAssert.AreEqual(new[] { "add", "keep", "update" }, stored.Select(entity => entity.Id).ToArray());
        Assert.AreEqual("other", stored[1].TenantId);
        Assert.AreEqual("after", stored[2].Name);
// {{#IF_TENANT}}
        Assert.AreEqual("scope", stored[2].TenantId);
// {{#ENDIF_TENANT}}
        Assert.AreEqual("original", stored[2].Creator);
    }

    [TestMethod]
    public async Task UpsertAsync_WhenIncomingKeysRepeat_ThrowsBeforeTrackingChanges()
    {
        // Arrange
        using SqliteConnection connection = ExtensionsTestDbContext.OpenDatabase(new ExtensionsTestEntity { Id = "existing" });
        using ExtensionsTestDbContext context = new(connection);
        ExtensionsTestEntity[] incoming = [new() { Id = "duplicate" }, new() { Id = "DUPLICATE" }];

        // Act
        Task upsert() => context.UpsertAsync(incoming, entity => entity.TenantId == string.Empty,
            entity => entity.Id, keyComparer: StringComparer.OrdinalIgnoreCase,
            cancellationToken: this.TestContext.CancellationToken);

        // Assert
        await Assert.ThrowsExactlyAsync<ArgumentException>(upsert);
        Assert.IsFalse(context.ChangeTracker.HasChanges());
    }

    [TestMethod]
    public async Task GetToDeleteKeysAsync_WhenScopeContainsOmittedRows_ReturnsKeysWithoutTracking()
    {
        // Arrange
        using SqliteConnection connection = ExtensionsTestDbContext.OpenDatabase(
            new() { Id = "keep", TenantId = "scope" },
            new() { Id = "delete", TenantId = "scope" },
            new() { Id = "other", TenantId = "outside" });
        using ExtensionsTestDbContext context = new(connection);
        context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.TrackAll;
        ExtensionsTestEntity[] incoming = [new() { Id = "keep" }];

        // Act
        HashSet<string> keys = await context.GetToDeleteKeysAsync(incoming,
            entity => entity.TenantId == "scope", entity => entity.Id,
            cancellationToken: this.TestContext.CancellationToken);

        // Assert
        CollectionAssert.AreEquivalent(new[] { "delete" }, keys.ToArray());
        Assert.IsEmpty(context.ChangeTracker.Entries());
        Assert.AreEqual(3, context.Set<ExtensionsTestEntity>().Count());
    }
}
