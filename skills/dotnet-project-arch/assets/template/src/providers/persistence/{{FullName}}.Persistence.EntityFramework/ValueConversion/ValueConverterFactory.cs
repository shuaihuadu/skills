// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 实体属性值转换器工厂，提供基于 <see cref="System.Text.Json"/> 的 EF Core <see cref="ValueConverter{TModel, TProvider}"/> 实例。
/// </summary>
public static class ValueConverterFactory
{
    private static readonly JsonSerializerOptions defaultSerializerOptions = JsonSerializerOptions.Default;

    /// <summary>
    /// <see cref="Dictionary{TKey, TValue}"/>（<see cref="string"/> 到 <see cref="int"/>）与 JSON 字符串的值转换器。
    /// </summary>
    public static readonly ValueConverter<Dictionary<string, int>, string> DictionaryStringIntValueConverter =
        CreateJsonConverter<Dictionary<string, int>>();

    /// <summary>
    /// <see cref="ConcurrentDictionary{TKey, TValue}"/>（<see cref="string"/> 到 <see cref="int"/>）与 JSON 字符串的值转换器。
    /// </summary>
    public static readonly ValueConverter<ConcurrentDictionary<string, int>, string> ConcurrentDictionaryStringIntValueConverter =
        CreateJsonConverter<ConcurrentDictionary<string, int>>();

    /// <summary>
    /// 可空 <see cref="Dictionary{TKey, TValue}"/>（<see cref="string"/> 到 <see cref="object"/>）与 JSON 字符串的值转换器。
    /// </summary>
    public static readonly ValueConverter<Dictionary<string, object?>?, string> DictionaryStringObjectValueConverter =
        new(
            v => Serialize(v, defaultSerializerOptions),
            v => DeserializeOrDefault<Dictionary<string, object?>>(v, defaultSerializerOptions));

    /// <summary>
    /// <see cref="ConcurrentQueue{T}"/>（<see cref="string"/>）与 JSON 字符串的值转换器。
    /// </summary>
    public static readonly ValueConverter<ConcurrentQueue<string>, string> ConcurrentQueueStringConverter =
        CreateJsonConverter<ConcurrentQueue<string>>();

    /// <summary>
    /// 创建非空可默认构造类型与 JSON 字符串之间的 EF Core <see cref="ValueConverter{TModel, TProvider}"/>。
    /// </summary>
    /// <typeparam name="T">模型属性类型。</typeparam>
    /// <param name="serializerOptions">自定义 JSON 序列化选项；为 <see langword="null"/> 时使用 <see cref="JsonSerializerOptions.Default"/>。</param>
    /// <returns>EF Core 值转换器实例。</returns>
    public static ValueConverter<T, string> CreateJsonConverter<T>(
        JsonSerializerOptions? serializerOptions = null)
        where T : new()
    {
        JsonSerializerOptions effectiveOptions = serializerOptions ?? defaultSerializerOptions;
        return new ValueConverter<T, string>(
            v => Serialize(v, effectiveOptions),
            v => DeserializeOrDefault<T>(v, effectiveOptions));
    }

    /// <summary>
    /// 创建可空引用类型与 JSON 字符串之间的 EF Core <see cref="ValueConverter{TModel, TProvider}"/>。
    /// 数据库中为 <see langword="null"/> 或空白字符串时还原为 <see langword="null"/>。
    /// </summary>
    /// <typeparam name="T">模型属性类型。</typeparam>
    /// <param name="serializerOptions">自定义 JSON 序列化选项；为 <see langword="null"/> 时使用 <see cref="JsonSerializerOptions.Default"/>。</param>
    /// <returns>EF Core 值转换器实例。</returns>
    public static ValueConverter<T?, string> CreateNullableJsonConverter<T>(
        JsonSerializerOptions? serializerOptions = null)
        where T : class
    {
        JsonSerializerOptions effectiveOptions = serializerOptions ?? defaultSerializerOptions;
        return new ValueConverter<T?, string>(
            v => Serialize(v, effectiveOptions),
            v => DeserializeNullable<T>(v, effectiveOptions));
    }

    private static string Serialize<T>(T? obj, JsonSerializerOptions serializerOptions)
    {
        if (obj is null)
        {
            Type type = typeof(T);

            // 字典类型同时实现了 IEnumerable，必须优先判定为 JSON 对象而非 JSON 数组
            if (IsDictionaryType(type))
            {
                return "{}";
            }

            if (type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type))
            {
                return "[]";
            }

            return "{}";
        }

        return JsonSerializer.Serialize(obj, serializerOptions);
    }

    private static T DeserializeOrDefault<T>(string? json, JsonSerializerOptions serializerOptions)
        where T : new()
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new T();
        }

        // 不吞掉 JsonException：损坏的持久化 JSON 应立即暴露，避免在后续 SaveChanges 时被空对象静默覆盖
        return JsonSerializer.Deserialize<T>(json, serializerOptions) ?? new T();
    }

    private static T? DeserializeNullable<T>(string? json, JsonSerializerOptions serializerOptions)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<T>(json, serializerOptions);
    }

    private static bool IsDictionaryType(Type type)
    {
        if (typeof(IDictionary).IsAssignableFrom(type))
        {
            return true;
        }

        if (IsGenericDictionaryInterface(type))
        {
            return true;
        }

        foreach (Type interfaceType in type.GetInterfaces())
        {
            if (IsGenericDictionaryInterface(interfaceType))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGenericDictionaryInterface(Type type)
    {
        if (!type.IsGenericType)
        {
            return false;
        }

        Type definition = type.GetGenericTypeDefinition();
        return definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>);
    }
}
