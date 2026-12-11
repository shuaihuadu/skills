// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

/// <inheritdoc />
internal sealed class PostgreSqlDesignTimeSqlGenerationHelper(ISqlGenerationHelper inner, string targetSchema) : ISqlGenerationHelper
{
    /// <inheritdoc />
    public string StatementTerminator => inner.StatementTerminator;
    /// <inheritdoc />
    public string BatchTerminator => inner.BatchTerminator;
    /// <inheritdoc />
    public string SingleLineCommentToken => inner.SingleLineCommentToken;
    /// <inheritdoc />
    public string StartTransactionStatement => inner.StartTransactionStatement;
    /// <inheritdoc />
    public string CommitTransactionStatement => inner.CommitTransactionStatement;

    /// <inheritdoc />
    public string GenerateParameterName(string name) => inner.GenerateParameterName(name);
    /// <inheritdoc />
    public void GenerateParameterName(StringBuilder builder, string name) => inner.GenerateParameterName(builder, name);
    /// <inheritdoc />
    public string GenerateParameterNamePlaceholder(string name) => inner.GenerateParameterNamePlaceholder(name);
    /// <inheritdoc />
    public void GenerateParameterNamePlaceholder(StringBuilder builder, string name) => inner.GenerateParameterNamePlaceholder(builder, name);
    /// <inheritdoc />
    public string DelimitIdentifier(string identifier) => inner.DelimitIdentifier(identifier);
    /// <inheritdoc />
    public void DelimitIdentifier(StringBuilder builder, string identifier) => inner.DelimitIdentifier(builder, identifier);
    /// <inheritdoc />
    public string DelimitIdentifier(string name, string? schema) => inner.DelimitIdentifier(name, schema ?? targetSchema);
    /// <inheritdoc />
    public void DelimitIdentifier(StringBuilder builder, string name, string? schema) => inner.DelimitIdentifier(builder, name, schema ?? targetSchema);
    /// <inheritdoc />
    public string DelimitJsonPathElement(string pathElement) => inner.DelimitJsonPathElement(pathElement);
    /// <inheritdoc />
    public string GenerateComment(string text) => inner.GenerateComment(text);
    /// <inheritdoc />
    public string GenerateCreateSavepointStatement(string name) => inner.GenerateCreateSavepointStatement(name);
    /// <inheritdoc />
    public string GenerateRollbackToSavepointStatement(string name) => inner.GenerateRollbackToSavepointStatement(name);
    /// <inheritdoc />
    public string GenerateReleaseSavepointStatement(string name) => inner.GenerateReleaseSavepointStatement(name);
}
