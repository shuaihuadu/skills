using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace {{FullName}}.Persistence.EntityFramework.Tests;

[TestClass]
public sealed class ValueConverterFactoryTests
{
    [TestMethod]
    public void CreateJsonConverter_WhenConvertingList_RoundTripsValuesAndDefaultsBlankInput()
    {
        // Arrange
        ValueConverter<List<string>, string> converter = ValueConverterFactory.CreateJsonConverter<List<string>>();

        // Act
        string json = converter.ConvertToProviderExpression.Compile()(["first", "second"]);
        Func<string, List<string>> deserialize = converter.ConvertFromProviderExpression.Compile();

        // Assert
        CollectionAssert.AreEqual(new[] { "first", "second" }, deserialize(json));
        Assert.IsEmpty(deserialize(" "));
    }

    [TestMethod]
    public void CreateNullableJsonConverter_WhenReadingBlankOrInvalidInput_DistinguishesMissingAndCorruptValues()
    {
        // Arrange
        ValueConverter<List<string>?, string> converter = ValueConverterFactory.CreateNullableJsonConverter<List<string>>();

        // Act
        Func<string, List<string>?> deserialize = converter.ConvertFromProviderExpression.Compile();

        // Assert
        Assert.IsNull(deserialize(" "));
        Assert.Throws<JsonException>(() => deserialize("["));
    }
}