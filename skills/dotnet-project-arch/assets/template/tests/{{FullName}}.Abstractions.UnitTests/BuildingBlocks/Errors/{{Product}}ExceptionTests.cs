// Copyright (c) {{Company}}. All rights reserved.

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace {{FullName}}.Abstractions.UnitTests.BuildingBlocks.Errors;

[TestClass]
public sealed class {{Product}}ExceptionTests
{
    [TestMethod]
    public void Constructor_WithoutParameters_UsesErrorCodeAsDefaultMessage()
    {
        // Arrange & Act
        {{Product}}Exception exception = new(CommonErrors.NotFound);

        // Assert
        Assert.AreEqual(CommonErrors.NotFound.Code, exception.Code);
        Assert.AreEqual(ErrorKind.NotFound, exception.Kind);
        Assert.AreEqual("not_found", exception.Message);
    }

    [TestMethod]
    public void Constructor_WithParameters_FormatsStructuredDiagnosticMessage()
    {
        // Arrange
        Dictionary<string, object?> parameters = new()
        {
            ["code"] = "alpha",
            ["referenceCount"] = 2,
        };

        // Act
        ConflictException exception = new(CommonErrors.Conflict, parameters);

        // Assert
        Assert.AreEqual(CommonErrors.Conflict.Code, exception.Code);
        Assert.AreEqual("conflict (code=alpha, referenceCount=2)", exception.Message);
    }

    [TestMethod]
    public void Constructor_WithExplicitDiagnosticMessage_PreservesProvidedMessage()
    {
        // Arrange & Act
        ConflictException exception = new(
            CommonErrors.Conflict,
            new Dictionary<string, object?> { ["code"] = "alpha" },
            diagnosticMessage: "internal diagnostic context");

        // Assert
        Assert.AreEqual("internal diagnostic context", exception.Message);
    }
}
