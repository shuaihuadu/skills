// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.PostgreSql;

internal sealed class PostgreSqlModelCacheKeyFactory : IModelCacheKeyFactory
{
    /// <inheritdoc />
    public object Create(DbContext context, bool designTime) => (context.GetType(), (context as PostgreSqlDbContext)?.Schema, designTime);
}
