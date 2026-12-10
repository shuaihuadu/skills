namespace {{FullName}}.Persistence.EntityFramework.Tests;

[TestClass]
public sealed class PropertyBuilderExtensionsTests
{
    [TestMethod]
    public void HasJsonConversion_WhenCollectionMutatesInPlace_PersistsMutation()
    {
        // Arrange
        using SqliteConnection connection = ExtensionsTestDbContext.OpenDatabase(
            new ExtensionsTestEntity { Id = "item", Tags = ["initial"] });
        using ExtensionsTestDbContext context = new(connection);
        ExtensionsTestEntity item = context.Set<ExtensionsTestEntity>().AsTracking().Single();
        Assert.IsFalse(context.ChangeTracker.HasChanges());

        // Act
        item.Tags.Add("added");
        int saved = context.SaveChanges();

        // Assert
        using ExtensionsTestDbContext reader = new(connection);
        Assert.AreEqual(1, saved);
        CollectionAssert.AreEqual(new[] { "initial", "added" }, reader.Set<ExtensionsTestEntity>().Single().Tags);
    }
}