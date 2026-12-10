// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Persistence.EntityFramework;

/// <summary>
/// 实体值比较器工厂，为集合及 JSON 持久化属性提供符合 EF Core 变更追踪契约的 <see cref="ValueComparer{T}"/> 实例。
/// </summary>
public static class ValueComparerFactory
{
    /// <summary>
    /// 创建适用于 <see cref="ConcurrentDictionary{TKey, TValue}"/> 的 <see cref="ValueComparer{T}"/>，按内容深度比较字典且忽略键顺序。
    /// </summary>
    /// <typeparam name="TKey">字典键类型，不能为 <see langword="null"/>。</typeparam>
    /// <typeparam name="TValue">字典值类型。</typeparam>
    /// <returns>用于 EF Core 变更追踪的 <see cref="ValueComparer{T}"/> 实例。</returns>
    public static ValueComparer<ConcurrentDictionary<TKey, TValue>> GetConcurrentDictionaryComparer<TKey, TValue>()
        where TKey : notnull
    {
        return new ValueComparer<ConcurrentDictionary<TKey, TValue>>(
            (left, right) => DictionaryEquals(left, right),
            dictionary => ComputeDictionaryHashCode(dictionary),
            dictionary => CreateConcurrentDictionarySnapshot(dictionary));
    }

    /// <summary>
    /// 创建适用于 <see cref="ConcurrentQueue{T}"/> 的有序值比较器（顺序敏感，且正确保留 <see langword="null"/> 快照语义）。
    /// </summary>
    /// <typeparam name="T">队列元素类型。</typeparam>
    /// <returns>用于 EF Core 变更追踪的 <see cref="ValueComparer{T}"/> 实例。</returns>
    public static ValueComparer<ConcurrentQueue<T>> CreateConcurrentQueueComparer<T>()
    {
        return new ValueComparer<ConcurrentQueue<T>>(
            (left, right) => SequenceEquals(left, right),
            queue => ComputeOrderedHashCode(queue),
            queue => CreateConcurrentQueueSnapshot(queue));
    }

    /// <summary>
    /// 创建适用于有序集合的 <see cref="ValueComparer{T}"/>（顺序敏感，且正确保留 <see langword="null"/> 快照语义）。
    /// </summary>
    /// <typeparam name="T">集合元素类型。</typeparam>
    /// <returns>用于 EF Core 变更追踪的 <see cref="ValueComparer{T}"/> 实例。</returns>
    public static ValueComparer<IEnumerable<T>> CreateOrderedComparer<T>()
    {
        return new ValueComparer<IEnumerable<T>>(
            (left, right) => SequenceEquals(left, right),
            collection => ComputeOrderedHashCode(collection),
            collection => CreateListSnapshot(collection)!);
    }

    /// <summary>
    /// 创建适用于无序集合的 <see cref="ValueComparer{T}"/>（忽略元素顺序，提供顺序无关哈希与独立快照）。
    /// </summary>
    /// <typeparam name="T">集合元素类型。</typeparam>
    /// <returns>用于 EF Core 变更追踪的 <see cref="ValueComparer{T}"/> 实例。</returns>
    public static ValueComparer<IEnumerable<T>> CreateUnOrderedComparer<T>()
    {
        return new ValueComparer<IEnumerable<T>>(
            (left, right) => UnorderedSetEquals(left, right),
            collection => ComputeUnorderedSetHashCode(collection),
            collection => CreateListSnapshot(collection)!);
    }

    /// <summary>
    /// 创建适用于 <see cref="IDictionary{TKey, TValue}"/> 的 <see cref="ValueComparer{T}"/>，
    /// 按内容深度比较字典（支持 <see cref="JsonElement"/> 值语义比较与克隆），忽略键存储顺序并支持 <see langword="null"/>。
    /// </summary>
    /// <typeparam name="TKey">字典键类型，不能为 <see langword="null"/>。</typeparam>
    /// <typeparam name="TValue">字典值类型。</typeparam>
    /// <returns>用于 EF Core 变更追踪的可空字典 <see cref="ValueComparer{T}"/> 实例。</returns>
    public static ValueComparer<IDictionary<TKey, TValue>?> CreateDictionaryComparer<TKey, TValue>()
        where TKey : notnull
    {
        return new ValueComparer<IDictionary<TKey, TValue>?>(
            (left, right) => DictionaryEquals(left, right),
            dictionary => ComputeDictionaryHashCode(dictionary),
            dictionary => CreateDictionarySnapshot(dictionary));
    }

    /// <summary>
    /// 创建基于 JSON 结构语义的通用 <see cref="ValueComparer{T}"/>，适用于任意可序列化为 JSON 的复杂对象或集合属性。
    /// </summary>
    /// <typeparam name="T">模型属性类型。</typeparam>
    /// <param name="serializerOptions">JSON 序列化选项；为 <see langword="null"/> 时使用 <see cref="JsonSerializerOptions.Default"/>。</param>
    /// <returns>用于 EF Core 变更追踪的 <see cref="ValueComparer{T}"/> 实例。</returns>
    public static ValueComparer<T> CreateJsonComparer<T>(JsonSerializerOptions? serializerOptions = null)
    {
        JsonSerializerOptions effectiveOptions = serializerOptions ?? JsonSerializerOptions.Default;

        return new ValueComparer<T>(
            (left, right) => JsonValueEquals(left, right, effectiveOptions),
            value => ComputeJsonObjectHashCode(value, effectiveOptions),
            value => CreateJsonSnapshot(value, effectiveOptions));
    }

    private static bool DictionaryEquals<TKey, TValue>(
        IDictionary<TKey, TValue>? left,
        IDictionary<TKey, TValue>? right)
        where TKey : notnull
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        foreach (KeyValuePair<TKey, TValue> entry in left)
        {
            if (!right.TryGetValue(entry.Key, out TValue? rightValue))
            {
                return false;
            }

            if (!ValueEquals(entry.Value, rightValue))
            {
                return false;
            }
        }

        return true;
    }

    private static int ComputeDictionaryHashCode<TKey, TValue>(IDictionary<TKey, TValue>? dictionary)
        where TKey : notnull
    {
        if (dictionary is null)
        {
            return 0;
        }

        // 使用 XOR 聚合各键值对哈希：O(N) 零额外分配、与遍历顺序无关，且不要求 TKey 实现 IComparable
        int hashCode = 0;
        foreach (KeyValuePair<TKey, TValue> entry in dictionary)
        {
            hashCode ^= HashCode.Combine(entry.Key, ComputeValueHashCode(entry.Value));
        }

        return hashCode;
    }

    private static Dictionary<TKey, TValue>? CreateDictionarySnapshot<TKey, TValue>(IDictionary<TKey, TValue>? dictionary)
        where TKey : notnull
    {
        if (dictionary is null)
        {
            return null;
        }

        Dictionary<TKey, TValue> snapshot = new(dictionary.Count);
        foreach (KeyValuePair<TKey, TValue> entry in dictionary)
        {
            snapshot[entry.Key] = CloneValue(entry.Value);
        }

        return snapshot;
    }

    private static ConcurrentDictionary<TKey, TValue> CreateConcurrentDictionarySnapshot<TKey, TValue>(
        ConcurrentDictionary<TKey, TValue>? source)
        where TKey : notnull
    {
        if (source is null)
        {
            return null!;
        }

        ConcurrentDictionary<TKey, TValue> snapshot = new();
        foreach (KeyValuePair<TKey, TValue> entry in source)
        {
            snapshot[entry.Key] = CloneValue(entry.Value);
        }

        return snapshot;
    }

    private static bool SequenceEquals<T>(IEnumerable<T>? left, IEnumerable<T>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return left.SequenceEqual(right, ValueSemanticEqualityComparer<T>.Instance);
    }

    private static int ComputeOrderedHashCode<T>(IEnumerable<T>? collection)
    {
        if (collection is null)
        {
            return 0;
        }

        HashCode hash = new();
        foreach (T item in collection)
        {
            hash.Add(ComputeValueHashCode(item));
        }

        return hash.ToHashCode();
    }

    private static bool UnorderedSetEquals<T>(IEnumerable<T>? left, IEnumerable<T>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        HashSet<T> leftSet = new(left, ValueSemanticEqualityComparer<T>.Instance);
        return leftSet.SetEquals(right);
    }

    private static int ComputeUnorderedSetHashCode<T>(IEnumerable<T>? collection)
    {
        if (collection is null)
        {
            return 0;
        }

        HashSet<T> uniqueItems = new(collection, ValueSemanticEqualityComparer<T>.Instance);
        int hashCode = 0;
        foreach (T item in uniqueItems)
        {
            hashCode ^= ComputeValueHashCode(item);
        }

        return hashCode;
    }

    private static ConcurrentQueue<T> CreateConcurrentQueueSnapshot<T>(ConcurrentQueue<T>? source)
    {
        if (source is null)
        {
            // 必须保留 null 快照，避免 ChangeTracker 将 null 与空队列误判为已修改
            return null!;
        }

        ConcurrentQueue<T> snapshot = new();
        foreach (T item in source)
        {
            snapshot.Enqueue(CloneValue(item));
        }

        return snapshot;
    }

    private static List<T>? CreateListSnapshot<T>(IEnumerable<T>? source)
    {
        if (source is null)
        {
            return null;
        }

        List<T> snapshot = [];
        foreach (T item in source)
        {
            snapshot.Add(CloneValue(item));
        }

        return snapshot;
    }

    private static bool JsonValueEquals<T>(T? left, T? right, JsonSerializerOptions serializerOptions)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        JsonElement leftElement = JsonSerializer.SerializeToElement(left, serializerOptions);
        JsonElement rightElement = JsonSerializer.SerializeToElement(right, serializerOptions);
        return JsonElement.DeepEquals(leftElement, rightElement);
    }

    private static int ComputeJsonObjectHashCode<T>(T? value, JsonSerializerOptions serializerOptions)
    {
        if (value is null)
        {
            return 0;
        }

        JsonElement element = JsonSerializer.SerializeToElement(value, serializerOptions);
        return ComputeJsonElementHashCode(element);
    }

    private static T CreateJsonSnapshot<T>(T value, JsonSerializerOptions serializerOptions)
    {
        if (value is null)
        {
            return default!;
        }

        string serialized = JsonSerializer.Serialize(value, serializerOptions);
        return JsonSerializer.Deserialize<T>(serialized, serializerOptions)!;
    }

    private static bool ValueEquals<TValue>(TValue? left, TValue? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        if (left is JsonElement leftElement && right is JsonElement rightElement)
        {
            return JsonElement.DeepEquals(leftElement, rightElement);
        }

        if (left is IDictionary<string, object?> leftDictionary && right is IDictionary<string, object?> rightDictionary)
        {
            return DictionaryEquals(leftDictionary, rightDictionary);
        }

        return EqualityComparer<TValue>.Default.Equals(left, right);
    }

    private static int ComputeValueHashCode<TValue>(TValue? value)
    {
        if (value is null)
        {
            return 0;
        }

        if (value is JsonElement element)
        {
            return ComputeJsonElementHashCode(element);
        }

        if (value is IDictionary<string, object?> dictionary)
        {
            return ComputeDictionaryHashCode(dictionary);
        }

        return EqualityComparer<TValue>.Default.GetHashCode(value);
    }

    private static TValue CloneValue<TValue>(TValue value)
    {
        if (value is JsonElement element)
        {
            return (TValue)(object)element.Clone();
        }

        if (value is IDictionary<string, object?> dictionary)
        {
            return (TValue)(object)CreateDictionarySnapshot(dictionary)!;
        }

        return value;
    }

    private static int ComputeJsonElementHashCode(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return 0;

            case JsonValueKind.True:
                return 1;

            case JsonValueKind.False:
                return 2;

            case JsonValueKind.String:
                return HashCode.Combine((int)JsonValueKind.String, element.GetString());

            case JsonValueKind.Number:
                string rawNumber = element.GetRawText();
                if (decimal.TryParse(rawNumber, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal decimalValue))
                {
                    return HashCode.Combine((int)JsonValueKind.Number, decimalValue);
                }

                if (element.TryGetDouble(out double doubleValue))
                {
                    return HashCode.Combine((int)JsonValueKind.Number, doubleValue);
                }

                return HashCode.Combine((int)JsonValueKind.Number, rawNumber);

            case JsonValueKind.Array:
                HashCode arrayHash = new();
                arrayHash.Add((int)JsonValueKind.Array);
                foreach (JsonElement item in element.EnumerateArray())
                {
                    arrayHash.Add(ComputeJsonElementHashCode(item));
                }

                return arrayHash.ToHashCode();

            case JsonValueKind.Object:
                int objectHash = (int)JsonValueKind.Object;
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    // XOR 聚合属性哈希以与 JsonElement.DeepEquals 的属性顺序无关语义对齐
                    objectHash ^= HashCode.Combine(property.Name, ComputeJsonElementHashCode(property.Value));
                }

                return objectHash;

            default:
                return HashCode.Combine((int)element.ValueKind, element.GetRawText());
        }
    }

    private sealed class ValueSemanticEqualityComparer<T> : IEqualityComparer<T>
    {
        public static ValueSemanticEqualityComparer<T> Instance { get; } = new();

        public bool Equals(T? x, T? y)
        {
            return ValueEquals(x, y);
        }

        public int GetHashCode(T obj)
        {
            return ComputeValueHashCode(obj);
        }
    }
}
