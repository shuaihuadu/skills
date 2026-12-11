namespace {{FullName}};

[TestClass]
public sealed class PagedResultTests
{
    [TestMethod]
    [DataRow(1, false, true)]
    [DataRow(2, true, false)]
    public void PageMetadata_WhenLastPageIsPartial_RoundsUp(int pageNumber, bool hasPreviousPage, bool hasNextPage)
    {
        // Arrange
        PagedResult<string> page = new(["item"], 21, pageNumber);

        // Act
        int totalPages = page.TotalPages;

        // Assert
        Assert.AreEqual(2, totalPages);
        Assert.AreEqual(hasPreviousPage, page.HasPreviousPage);
        Assert.AreEqual(hasNextPage, page.HasNextPage);
    }

    [TestMethod]
    public void TotalPages_WhenPageSizeIsZero_ThrowsArgumentException()
    {
        // Arrange
        PagedResult<string> page = new([], 0, 1, 0);

        // Act / Assert
        Assert.ThrowsExactly<ArgumentException>(() => _ = page.TotalPages);
    }
}
