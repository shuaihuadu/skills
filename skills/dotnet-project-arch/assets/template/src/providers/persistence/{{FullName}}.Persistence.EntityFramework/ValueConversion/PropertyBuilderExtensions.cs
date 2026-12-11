// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 面向 EF Core <see cref="PropertyBuilder{TProperty}"/> 的 JSON 值转换与比较器配置扩展方法。
/// </summary>
public static class PropertyBuilderExtensions
{
    /// <summary>
    /// 为属性原子性地配置基于 <see cref="System.Text.Json"/> 的值转换器及结构等价 <see cref="ValueComparer{T}"/>，
    /// 避免遗漏值比较器导致 EF Core 变更追踪失效。
    /// </summary>
    /// <typeparam name="TProperty">实体属性类型。</typeparam>
    /// <param name="propertyBuilder">属性配置构建器。</param>
    /// <param name="serializerOptions">可选的 JSON 序列化选项；为 <see langword="null"/> 时使用 <see cref="JsonSerializerOptions.Default"/>。</param>
    /// <returns>配置后的属性构建器。</returns>
    public static PropertyBuilder<TProperty> HasJsonConversion<TProperty>(
        this PropertyBuilder<TProperty> propertyBuilder,
        JsonSerializerOptions? serializerOptions = null)
    {
        ArgumentNullException.ThrowIfNull(propertyBuilder);

        JsonSerializerOptions effectiveOptions = serializerOptions ?? JsonSerializerOptions.Default;

        ValueConverter<TProperty, string> converter = new(
            value => JsonSerializer.Serialize(value, effectiveOptions),
            json => string.IsNullOrWhiteSpace(json)
                ? default!
                : JsonSerializer.Deserialize<TProperty>(json, effectiveOptions)!);

        ValueComparer<TProperty> comparer = ValueComparerFactory.CreateJsonComparer<TProperty>(effectiveOptions);

        return propertyBuilder.HasConversion(converter, comparer);
    }
}
