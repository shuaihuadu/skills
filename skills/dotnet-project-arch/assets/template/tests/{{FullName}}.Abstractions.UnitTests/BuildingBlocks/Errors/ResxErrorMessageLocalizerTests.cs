// Copyright (c) {{Company}}. All rights reserved.

using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace {{FullName}}.Abstractions.UnitTests.BuildingBlocks.Errors;

[TestClass]
public sealed class ResxErrorMessageLocalizerTests
{
    [TestMethod]
    public void Localize_WithParameters_ReplacesPlaceholdersForRequestedCulture()
    {
        // Arrange
        ResxErrorMessageLocalizer localizer = new();
        Dictionary<string, object?> parameters = new() { ["value"] = "alpha" };

        // Act
        LocalizedErrorMessage zhMessage = localizer.Localize(
            CommonErrors.ValidationDuplicateItem.Code,
            ErrorKind.Validation,
            parameters,
            CultureInfo.GetCultureInfo("zh-CN"));
        LocalizedErrorMessage enMessage = localizer.Localize(
            CommonErrors.ValidationDuplicateItem.Code,
            ErrorKind.Validation,
            parameters,
            CultureInfo.GetCultureInfo("en-US"));

        // Assert
        Assert.AreEqual("存在重复项", zhMessage.Title);
        Assert.Contains("alpha", zhMessage.Detail);
        Assert.AreEqual("Duplicate item", enMessage.Title);
        Assert.Contains("alpha", enMessage.Detail);
    }

    [TestMethod]
    public void Localize_UnknownCode_FallsBackToKindTemplate()
    {
        // Arrange
        ResxErrorMessageLocalizer localizer = new();

        // Act
        LocalizedErrorMessage localized = localizer.Localize(
            "unknown.custom_code",
            ErrorKind.DependencyUnavailable,
            culture: CultureInfo.GetCultureInfo("en-US"));

        // Assert
        Assert.AreEqual("Service temporarily unavailable", localized.Title);
        Assert.IsFalse(string.IsNullOrWhiteSpace(localized.Detail));
    }

    [TestMethod]
    public void FormatTemplate_MissingOrExtraParametersAndUnmatchedBraces_DoesNotThrow()
    {
        // Arrange
        CultureInfo culture = CultureInfo.GetCultureInfo("en-US");
        Dictionary<string, object?> parameters = new()
        {
            ["maxLength"] = 200,
            ["unused"] = "ignored",
        };

        // Act
        string formatted = ResxErrorMessageLocalizer.FormatTemplate(
            "Max {maxLength}, missing {other}, raw {not-a-placeholder} and {",
            parameters,
            culture);

        // Assert
        Assert.AreEqual("Max 200, missing {other}, raw {not-a-placeholder} and {", formatted);
    }

    [TestMethod]
    [DataRow("zh-CN", "zh-CN")]
    [DataRow("zh-Hans", "zh-CN")]
    [DataRow("zh", "zh-CN")]
    [DataRow("en-US", "en-US")]
    [DataRow("en-GB", "en-US")]
    [DataRow("en", "en-US")]
    [DataRow("ja-JP", "zh-CN")]
    public void ResolveCultureName_MapsSupportedParentAndDefaultCultures(string input, string expected)
    {
        // Arrange
        CultureInfo culture = CultureInfo.GetCultureInfo(input);

        // Act
        string resolved = ResxErrorMessageLocalizer.ResolveCultureName(culture);

        // Assert
        Assert.AreEqual(expected, resolved);
    }
}
