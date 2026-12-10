// Copyright (c) {{Company}}. All rights reserved.

using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace {{FullName}}.Abstractions.UnitTests.BuildingBlocks.Errors;

[TestClass]
public sealed partial class ErrorCatalogIntegrityTests
{
    [TestMethod]
    public void AllErrorDescriptors_HaveValidUniqueCodesAndCompleteLocalizedTemplates()
    {
        // Arrange
        ResxErrorMessageLocalizer localizer = new();
        List<ErrorDescriptor> descriptors = DiscoverErrorDescriptors(typeof(ErrorDescriptor).Assembly);
        HashSet<string> seenCodes = new(StringComparer.Ordinal);

        // Act & Assert
        Assert.IsTrue(descriptors.Count > 0, "Expected at least one ErrorDescriptor in Abstractions.");

        foreach (ErrorDescriptor descriptor in descriptors)
        {
            Assert.IsTrue(
                descriptor.Code.Length <= 128,
                $"Error code '{descriptor.Code}' exceeds 128 characters.");
            Assert.IsTrue(
                ErrorCodePattern().IsMatch(descriptor.Code),
                $"Error code '{descriptor.Code}' does not match snake_case / domain.reason pattern.");
            Assert.IsTrue(
                seenCodes.Add(descriptor.Code),
                $"Duplicate error code '{descriptor.Code}' detected.");

            HashSet<string>? baselinePlaceholders = null;
            foreach (string culture in localizer.SupportedCultures)
            {
                bool found = localizer.TryGetTemplate(culture, descriptor.Code, out ErrorMessageTemplate? template);
                Assert.IsTrue(found, $"Missing '{culture}' template for error code '{descriptor.Code}'.");
                Assert.IsNotNull(template);
                Assert.IsFalse(
                    string.IsNullOrWhiteSpace(template.Title),
                    $"Empty title for '{descriptor.Code}' in '{culture}'.");
                Assert.IsFalse(
                    string.IsNullOrWhiteSpace(template.Detail),
                    $"Empty detail for '{descriptor.Code}' in '{culture}'.");

                HashSet<string> placeholders = ExtractPlaceholders(template.Title, template.Detail);
                if (baselinePlaceholders is null)
                {
                    baselinePlaceholders = placeholders;
                }
                else
                {
                    Assert.IsTrue(
                        baselinePlaceholders.SetEquals(placeholders),
                        $"Placeholder mismatch for '{descriptor.Code}' in '{culture}'.");
                }
            }
        }
    }

    private static List<ErrorDescriptor> DiscoverErrorDescriptors(Assembly assembly)
    {
        List<ErrorDescriptor> result = [];
        foreach (Type type in assembly.GetTypes())
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Static);
            foreach (FieldInfo field in fields)
            {
                if (field.FieldType == typeof(ErrorDescriptor)
                    && field.GetValue(null) is ErrorDescriptor descriptor)
                {
                    result.Add(descriptor);
                }
            }
        }

        return result;
    }

    private static HashSet<string> ExtractPlaceholders(string title, string detail)
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (Match match in PlaceholderPattern().Matches(title))
        {
            names.Add(match.Groups["name"].Value);
        }

        foreach (Match match in PlaceholderPattern().Matches(detail))
        {
            names.Add(match.Groups["name"].Value);
        }

        return names;
    }

    [GeneratedRegex(@"^[a-z0-9]+([_.][a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ErrorCodePattern();

    [GeneratedRegex(@"\{(?<name>[a-zA-Z_][a-zA-Z0-9_]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderPattern();
}
