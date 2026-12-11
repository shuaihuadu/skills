namespace {{FullName}};

[TestClass]
public sealed class CursorPagedResultTests
{
    [TestMethod]
    [DataRow(null, false)]
    [DataRow("Item-01", true)]
    public void HasMore_WithOrWithoutNextCursor_ReflectsWhetherAnotherPageExists(string? nextCursor, bool expected)
    {
        // Arrange
        CursorPagedResult<string> page = new() { Items = ["Item-01"], NextCursor = nextCursor };

        // Act
        bool hasMore = page.HasMore;

        // Assert
        Assert.AreEqual(expected, hasMore);
    }
}
