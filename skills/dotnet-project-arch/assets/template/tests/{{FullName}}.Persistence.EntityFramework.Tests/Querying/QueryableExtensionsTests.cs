namespace {{FullName}}.Persistence.EntityFramework.Tests;

[TestClass]
public sealed class QueryableExtensionsTests
{
    [TestMethod]
    public void ApplyFilter_WhenCombiningConditions_ReturnsOrderedMatches()
    {
        // Arrange
        using SqliteConnection connection = ExtensionsTestDbContext.OpenDatabase(
            new() { Id = "name-match", TenantId = "scope", Name = "active alpha", Rank = 2 },
            new() { Id = "creator-match", TenantId = "scope", Name = "active beta", Creator = "alpha", Rank = 2 },
            new() { Id = "lower-bound", TenantId = "scope", Name = "active alpha low", Rank = 1 },
            new() { Id = "no-or-match", TenantId = "scope", Name = "active gamma", Rank = 2 },
            new() { Id = "no-prefix", TenantId = "scope", Name = "inactive alpha", Rank = 2 },
            new() { Id = "out-of-range", TenantId = "scope", Name = "active alpha high", Rank = 3 },
            new() { Id = "other-tenant", TenantId = "other", Name = "active alpha", Rank = 2 });
        using ExtensionsTestDbContext context = new(connection);
        QueryFilter<ExtensionsTestEntity> filter = new()
        {
            ExactMatchFilters = { [entity => entity.TenantId] = "scope" },
            RangeFilters = { [entity => entity.Rank] = (1, 2) },
            StringLikeFilters = { [entity => entity.Name] = new() { Term = "active ", Pattern = LikePattern.StartsWith } },
            StringLikeAnyGroups =
            {
                new()
                {
                    [entity => entity.Name] = new() { Term = "alpha" },
                    [entity => entity.Creator] = new() { Term = "alpha" },
                },
            },
        };

        // Act
        string[] ids = context.Set<ExtensionsTestEntity>()
            .ApplyFilter(filter)
            .WhereIf(false, entity => entity.Rank == 0)
            .OrderByDescendingDynamic(nameof(ExtensionsTestEntity.Rank))
            .ThenByDynamic(nameof(ExtensionsTestEntity.Id))
            .Select(entity => entity.Id)
            .ToArray();

        // Assert
        CollectionAssert.AreEqual(new[] { "creator-match", "name-match", "lower-bound" }, ids);
    }

    [TestMethod]
    [DataRow(" ")]
    [DataRow("Name.Missing")]
    public void OrderByDynamic_WhenPathIsInvalid_ThrowsArgumentException(string propertyName)
    {
        // Arrange
        IQueryable<ExtensionsTestEntity> query = Array.Empty<ExtensionsTestEntity>().AsQueryable();

        // Act
        Action order = () => query.OrderByDynamic(propertyName);

        // Assert
        Assert.Throws<ArgumentException>(order);
    }
}