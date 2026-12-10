using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace {{FullName}}.Persistence.EntityFramework.Tests;

[TestClass]
public sealed class ValueComparerFactoryTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CollectionComparer_WhenOrderChanges_UsesConfiguredOrderSemanticsAndKeepsSnapshot(bool ignoreOrder)
    {
        // Arrange
        ValueComparer<IEnumerable<string>> comparer = ignoreOrder
            ? ValueComparerFactory.CreateUnOrderedComparer<string>()
            : ValueComparerFactory.CreateOrderedComparer<string>();
        List<string> values = ["first", "second"];

        // Act
        IEnumerable<string> snapshot = comparer.Snapshot(values);
        values.Reverse();

        // Assert
        CollectionAssert.AreEqual(new[] { "first", "second" }, snapshot.ToArray());
        Assert.AreEqual(ignoreOrder, comparer.Equals(snapshot, values));
        if (ignoreOrder)
        {
            Assert.AreEqual(comparer.GetHashCode(snapshot), comparer.GetHashCode(values));
        }
    }
}