// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 面向 EF Core 的 <see cref="IQueryable{T}"/> 排序与动态过滤扩展方法。
/// </summary>
public static class QueryableExtensions
{
    private const string LikeEscapeCharacter = "\\";

    private static readonly PropertyInfo efFunctionsProperty =
        typeof(EF).GetProperty(nameof(EF.Functions))!;

    private static readonly MethodInfo likeMethod =
        typeof(DbFunctionsExtensions).GetMethod(
            nameof(DbFunctionsExtensions.Like),
            [typeof(DbFunctions), typeof(string), typeof(string)])!;

    private static readonly MethodInfo likeWithEscapeMethod =
        typeof(DbFunctionsExtensions).GetMethod(
            nameof(DbFunctionsExtensions.Like),
            [typeof(DbFunctions), typeof(string), typeof(string), typeof(string)])!;

    private static readonly ConcurrentDictionary<(Type EntityType, string PropertyPath), (Type PropertyType, LambdaExpression Selector)> propertySelectorCache = new();

    private static readonly ConcurrentDictionary<Type, (Type BoxType, ConstructorInfo Constructor, PropertyInfo ValueProperty)> parameterBoxCache = new();

    #region Order By

    /// <summary>
    /// 按指定属性路径进行强类型动态升序排序，支持点分隔的嵌套属性（例如 <c>Tenant.Name</c>）。
    /// </summary>
    /// <typeparam name="T">查询元素类型。</typeparam>
    /// <param name="source">源查询。</param>
    /// <param name="propertyName">排序属性名称或嵌套属性路径（忽略大小写，优先匹配精确大小写）。</param>
    /// <returns>排序后的查询。</returns>
    public static IOrderedQueryable<T> OrderByDynamic<T>(this IQueryable<T> source, string propertyName)
    {
        return ApplyOrdering(source, propertyName, nameof(Queryable.OrderBy));
    }

    /// <summary>
    /// 按指定属性路径进行强类型动态降序排序，支持点分隔的嵌套属性（例如 <c>Tenant.Name</c>）。
    /// </summary>
    /// <typeparam name="T">查询元素类型。</typeparam>
    /// <param name="source">源查询。</param>
    /// <param name="propertyName">排序属性名称或嵌套属性路径（忽略大小写，优先匹配精确大小写）。</param>
    /// <returns>排序后的查询。</returns>
    public static IOrderedQueryable<T> OrderByDescendingDynamic<T>(this IQueryable<T> source, string propertyName)
    {
        return ApplyOrdering(source, propertyName, nameof(Queryable.OrderByDescending));
    }

    /// <summary>
    /// 在已有排序基础上按指定属性路径追加强类型动态升序排序。
    /// </summary>
    /// <typeparam name="T">查询元素类型。</typeparam>
    /// <param name="source">已排序的源查询。</param>
    /// <param name="propertyName">次级排序属性名称或嵌套属性路径。</param>
    /// <returns>追加排序后的查询。</returns>
    public static IOrderedQueryable<T> ThenByDynamic<T>(this IOrderedQueryable<T> source, string propertyName)
    {
        return ApplyOrdering(source, propertyName, nameof(Queryable.ThenBy));
    }

    /// <summary>
    /// 在已有排序基础上按指定属性路径追加强类型动态降序排序。
    /// </summary>
    /// <typeparam name="T">查询元素类型。</typeparam>
    /// <param name="source">已排序的源查询。</param>
    /// <param name="propertyName">次级排序属性名称或嵌套属性路径。</param>
    /// <returns>追加排序后的查询。</returns>
    public static IOrderedQueryable<T> ThenByDescendingDynamic<T>(this IOrderedQueryable<T> source, string propertyName)
    {
        return ApplyOrdering(source, propertyName, nameof(Queryable.ThenByDescending));
    }

    private static IOrderedQueryable<T> ApplyOrdering<T>(
        IQueryable<T> source,
        string propertyName,
        string queryableMethodName)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);

        (Type propertyType, LambdaExpression keySelector) = GetOrCreatePropertySelector<T>(propertyName.Trim());

        // 使用强类型泛型 OrderBy/ThenBy<T, TProperty>，避免值类型装箱为 object 影响 EF Core 翻译与比较开销
        MethodCallExpression callExpression = Expression.Call(
            typeof(Queryable),
            queryableMethodName,
            [typeof(T), propertyType],
            source.Expression,
            Expression.Quote(keySelector));

        return (IOrderedQueryable<T>)source.Provider.CreateQuery<T>(callExpression);
    }

    private static (Type PropertyType, LambdaExpression Selector) GetOrCreatePropertySelector<T>(string propertyPath)
    {
        (Type, string) cacheKey = (typeof(T), propertyPath);
        if (propertySelectorCache.TryGetValue(cacheKey, out (Type PropertyType, LambdaExpression Selector) cached))
        {
            return cached;
        }

        (Type PropertyType, LambdaExpression Selector) resolved = BuildPropertySelector<T>(propertyPath);
        // 仅在属性路径校验通过后写入缓存，防止非法输入导致缓存无限增长
        propertySelectorCache.TryAdd(cacheKey, resolved);
        return resolved;
    }

    private static (Type PropertyType, LambdaExpression Selector) BuildPropertySelector<T>(string propertyPath)
    {
        string[] segments = propertyPath.Split('.');
        ParameterExpression parameter = Expression.Parameter(typeof(T), "x");
        Expression currentExpression = parameter;
        Type currentType = typeof(T);

        foreach (string rawSegment in segments)
        {
            string segment = rawSegment.Trim();
            if (segment.Length == 0)
            {
                throw new ArgumentException($"Invalid property path '{propertyPath}'.", nameof(propertyPath));
            }

            PropertyInfo property = ResolveProperty(currentType, segment, propertyPath);
            currentExpression = Expression.Property(currentExpression, property);
            currentType = property.PropertyType;
        }

        LambdaExpression selector = Expression.Lambda(currentExpression, parameter);
        return (currentType, selector);
    }

    private static PropertyInfo ResolveProperty(Type declaringType, string propertyName, string fullPath)
    {
        PropertyInfo[] properties = declaringType.GetProperties(BindingFlags.Instance | BindingFlags.Public);
        PropertyInfo? caseInsensitiveMatch = null;

        foreach (PropertyInfo property in properties)
        {
            if (property.GetIndexParameters().Length != 0)
            {
                continue;
            }

            if (string.Equals(property.Name, propertyName, StringComparison.Ordinal))
            {
                return property;
            }

            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                if (caseInsensitiveMatch is not null)
                {
                    throw new ArgumentException(
                        $"Property '{propertyName}' in path '{fullPath}' is ambiguous on type '{declaringType.FullName}'.",
                        nameof(propertyName));
                }

                caseInsensitiveMatch = property;
            }
        }

        return caseInsensitiveMatch
            ?? throw new ArgumentException(
                $"Property '{propertyName}' in path '{fullPath}' was not found on type '{declaringType.FullName}'.",
                nameof(propertyName));
    }

    #endregion

    #region Filter

    /// <summary>
    /// 当指定条件成立时向查询追加强类型过滤谓词，否则原样返回源查询。
    /// </summary>
    /// <typeparam name="T">查询元素类型。</typeparam>
    /// <param name="source">源查询。</param>
    /// <param name="condition">是否应用过滤条件。</param>
    /// <param name="predicate">过滤条件表达式。</param>
    /// <returns>应用条件过滤后的查询。</returns>
    public static IQueryable<T> WhereIf<T>(
        this IQueryable<T> source,
        bool condition,
        Expression<Func<T, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);

        return condition ? source.Where(predicate) : source;
    }

    /// <summary>
    /// 将 <see cref="QueryFilter{T}"/> 中定义的所有非空过滤条件以参数化表达式树的方式应用到查询。
    /// </summary>
    /// <typeparam name="T">查询元素类型。</typeparam>
    /// <param name="query">源查询。</param>
    /// <param name="filter">查询过滤条件容器。</param>
    /// <returns>应用过滤条件后的查询。</returns>
    public static IQueryable<T> ApplyFilter<T>(this IQueryable<T> query, QueryFilter<T> filter)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(filter);

        query = ApplyStringLikeFilters(query, filter.StringLikeFilters);
        query = ApplyStringLikeAnyGroups(query, filter.StringLikeAnyGroups);
        query = ApplyExactMatchFilters(query, filter.ExactMatchFilters);
        query = ApplyRangeFilters(query, filter.RangeFilters);

        return query;
    }

    private static IQueryable<T> ApplyStringLikeFilters<T>(
        IQueryable<T> query,
        Dictionary<Expression<Func<T, string?>>, StringValueLikePattern>? stringLikeFilters)
    {
        if (stringLikeFilters is null || stringLikeFilters.Count == 0)
        {
            return query;
        }

        foreach (KeyValuePair<Expression<Func<T, string?>>, StringValueLikePattern> item in stringLikeFilters)
        {
            StringValueLikePattern? pattern = item.Value;
            if (pattern is null || string.IsNullOrWhiteSpace(pattern.Term))
            {
                continue;
            }

            Expression<Func<T, string?>> propertySelector = item.Key;
            Expression likeCall = BuildLikeBody(
                propertySelector.Body,
                pattern.Term,
                pattern.Pattern,
                pattern.CustomPattern);

            query = query.Where(Expression.Lambda<Func<T, bool>>(likeCall, propertySelector.Parameters[0]));
        }

        return query;
    }

    private static IQueryable<T> ApplyStringLikeAnyGroups<T>(
        IQueryable<T> query,
        IList<Dictionary<Expression<Func<T, string?>>, StringValueLikePattern>>? anyGroups)
    {
        if (anyGroups is null || anyGroups.Count == 0)
        {
            return query;
        }

        foreach (Dictionary<Expression<Func<T, string?>>, StringValueLikePattern>? group in anyGroups)
        {
            if (group is null || group.Count == 0)
            {
                continue;
            }

            ParameterExpression sharedParameter = Expression.Parameter(typeof(T), "x");
            Expression? combinedBody = null;

            foreach (KeyValuePair<Expression<Func<T, string?>>, StringValueLikePattern> item in group)
            {
                StringValueLikePattern? pattern = item.Value;
                if (pattern is null || string.IsNullOrWhiteSpace(pattern.Term))
                {
                    continue;
                }

                Expression<Func<T, string?>> propertySelector = item.Key;
                Expression reboundBody = ParameterReplaceVisitor.Replace(
                    propertySelector.Body,
                    propertySelector.Parameters[0],
                    sharedParameter);
                Expression likeCall = BuildLikeBody(
                    reboundBody,
                    pattern.Term,
                    pattern.Pattern,
                    pattern.CustomPattern);

                combinedBody = combinedBody is null
                    ? likeCall
                    : Expression.OrElse(combinedBody, likeCall);
            }

            if (combinedBody is not null)
            {
                query = query.Where(Expression.Lambda<Func<T, bool>>(combinedBody, sharedParameter));
            }
        }

        return query;
    }

    private static IQueryable<T> ApplyExactMatchFilters<T>(
        IQueryable<T> query,
        Dictionary<Expression<Func<T, object>>, object?>? exactMatchFilters)
    {
        if (exactMatchFilters is null || exactMatchFilters.Count == 0)
        {
            return query;
        }

        foreach (KeyValuePair<Expression<Func<T, object>>, object?> item in exactMatchFilters)
        {
            if (item.Value is not null)
            {
                query = query.Where(BuildComparableExpression(item.Key, item.Value, Expression.Equal));
            }
        }

        return query;
    }

    private static IQueryable<T> ApplyRangeFilters<T>(
        IQueryable<T> query,
        Dictionary<Expression<Func<T, object>>, (object? Min, object? Max)>? rangeFilters)
    {
        if (rangeFilters is null || rangeFilters.Count == 0)
        {
            return query;
        }

        foreach (KeyValuePair<Expression<Func<T, object>>, (object? Min, object? Max)> item in rangeFilters)
        {
            if (item.Value.Min is not null)
            {
                query = query.Where(BuildComparableExpression(item.Key, item.Value.Min, Expression.GreaterThanOrEqual));
            }

            if (item.Value.Max is not null)
            {
                query = query.Where(BuildComparableExpression(item.Key, item.Value.Max, Expression.LessThanOrEqual));
            }
        }

        return query;
    }

    private static MethodCallExpression BuildLikeBody(
        Expression propertyAccess,
        string value,
        LikePattern pattern,
        string? customPattern)
    {
        string trimmedValue = value.Trim();
        // 使用静态属性访问 EF.Functions，与 C# 编译器生成的表达式树一致
        MemberExpression efFunctionsExpression = Expression.Property(null, efFunctionsProperty);

        if (pattern == LikePattern.Custom)
        {
            ArgumentNullException.ThrowIfNull(customPattern);

            if (string.IsNullOrWhiteSpace(customPattern))
            {
                throw new ArgumentException("Custom LIKE pattern cannot be empty or whitespace.", nameof(customPattern));
            }

            string customPatternValue = customPattern.Replace("{value}", trimmedValue, StringComparison.Ordinal);
            Expression customPatternExpression = CreateParameterExpression(customPatternValue, typeof(string));
            return Expression.Call(likeMethod, efFunctionsExpression, propertyAccess, customPatternExpression);
        }

        string escapedValue = EscapeLikeValue(trimmedValue);
        string patternValue = pattern switch
        {
            LikePattern.Contains => $"%{escapedValue}%",
            LikePattern.StartsWith => $"{escapedValue}%",
            LikePattern.EndsWith => $"%{escapedValue}",
            _ => throw new NotSupportedException($"Unsupported LIKE pattern: '{pattern}'.")
        };

        Expression patternExpression = CreateParameterExpression(patternValue, typeof(string));
        // 转义符使用常量表达式，使 SQL Server / PostgreSQL 均生成固定 ESCAPE 字面量以利于执行计划优化
        ConstantExpression escapeExpression = Expression.Constant(LikeEscapeCharacter, typeof(string));

        return Expression.Call(
            likeWithEscapeMethod,
            efFunctionsExpression,
            propertyAccess,
            patternExpression,
            escapeExpression);
    }

    private static string EscapeLikeValue(string value)
    {
        return value
            .Replace(LikeEscapeCharacter, LikeEscapeCharacter + LikeEscapeCharacter, StringComparison.Ordinal)
            .Replace("%", LikeEscapeCharacter + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscapeCharacter + "_", StringComparison.Ordinal);
    }

    private static Expression<Func<TEntity, bool>> BuildComparableExpression<TEntity>(
        Expression<Func<TEntity, object>> propertySelector,
        object value,
        Func<Expression, Expression, BinaryExpression> compareFunction)
    {
        ParameterExpression parameter = propertySelector.Parameters[0];
        Expression propertyAccess = propertySelector.Body;

        // 解包值类型或可空值类型到 object 的装箱 Convert 节点
        while (propertyAccess is UnaryExpression unary
            && (unary.NodeType == ExpressionType.Convert || unary.NodeType == ExpressionType.ConvertChecked)
            && unary.Type == typeof(object))
        {
            propertyAccess = unary.Operand;
        }

        Type propertyType = propertyAccess.Type;
        object convertedValue = ConvertFilterValue(value, propertyType);

        Expression valueExpression = CreateParameterExpression(convertedValue, propertyType);
        BinaryExpression comparison = compareFunction(propertyAccess, valueExpression);

        return Expression.Lambda<Func<TEntity, bool>>(comparison, parameter);
    }

    private static object ConvertFilterValue(object value, Type propertyType)
    {
        Type targetType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        Type valueType = value.GetType();

        if (valueType.IsEnum)
        {
            if (targetType.IsEnum)
            {
                if (targetType != valueType)
                {
                    throw new ArgumentException(
                        $"Enum value of type '{valueType.FullName}' does not match property type '{targetType.FullName}'.",
                        nameof(value));
                }

                return value;
            }

            return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
        }

        if (targetType.IsEnum)
        {
            if (value is string enumName)
            {
                return Enum.Parse(targetType, enumName, ignoreCase: true);
            }

            object underlyingNumeric = Convert.ChangeType(
                value,
                Enum.GetUnderlyingType(targetType),
                CultureInfo.InvariantCulture);
            return Enum.ToObject(targetType, underlyingNumeric);
        }

        if (targetType.IsAssignableFrom(valueType))
        {
            return value;
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 通过闭包等价的成员访问表达式包装过滤值，使 EF Core 生成 SQL 参数而非内联字面量，避免污染查询缓存。
    /// </summary>
    private static MemberExpression CreateParameterExpression(object? value, Type targetType)
    {
        (Type boxType, ConstructorInfo constructor, PropertyInfo valueProperty) = parameterBoxCache.GetOrAdd(
            targetType,
            static type =>
            {
                Type genericBoxType = typeof(ParameterBox<>).MakeGenericType(type);
                ConstructorInfo genericConstructor = genericBoxType.GetConstructor([type])!;
                PropertyInfo genericValueProperty = genericBoxType.GetProperty(nameof(ParameterBox<object>.Value))!;
                return (genericBoxType, genericConstructor, genericValueProperty);
            });

        object boxInstance = constructor.Invoke([value]);
        return Expression.Property(Expression.Constant(boxInstance, boxType), valueProperty);
    }

    private sealed class ParameterBox<TValue>(TValue value)
    {
        public TValue Value { get; } = value;
    }

    private sealed class ParameterReplaceVisitor(
        ParameterExpression sourceParameter,
        ParameterExpression targetParameter) : ExpressionVisitor
    {
        public static Expression Replace(
            Expression expression,
            ParameterExpression sourceParameter,
            ParameterExpression targetParameter)
        {
            ParameterReplaceVisitor visitor = new(sourceParameter, targetParameter);
            return visitor.Visit(expression)!;
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            return ReferenceEquals(node, sourceParameter)
                ? targetParameter
                : base.VisitParameter(node);
        }
    }

    #endregion
}
