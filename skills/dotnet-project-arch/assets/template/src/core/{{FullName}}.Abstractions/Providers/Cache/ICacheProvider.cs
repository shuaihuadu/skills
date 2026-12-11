// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 缓存可从真实数据源重新获取的数据，不用于保存权威状态。
/// </summary>
/// <remarks>
/// 提供程序故障不视为缓存未命中，由调用方决定是否回源。
/// </remarks>
public interface ICacheProvider
{
    /// <summary>
    /// 读取指定键的缓存值。
    /// </summary>
    /// <typeparam name="TKey">键的类型。同一个键在各操作中应使用相同的键类型和稳定的序列化表示。</typeparam>
    /// <typeparam name="TValue">值的类型，应与写入时兼容；需要区分未命中和值类型的默认值时使用可空值类型。</typeparam>
    /// <param name="key">要读取的非空键。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>读取到的值；键不存在或已过期时返回 <see langword="default"/>。</returns>
    Task<TValue?> GetAsync<TKey, TValue>(TKey key, CancellationToken cancellationToken = default);

    /// <summary>
    /// 写入或覆盖指定键的缓存值，并替换该键原有的过期设置。
    /// </summary>
    /// <typeparam name="TKey">键的类型。</typeparam>
    /// <typeparam name="TValue">值的类型。</typeparam>
    /// <param name="key">要写入的非空键。</param>
    /// <param name="value">要缓存的非空值。</param>
    /// <param name="expiration">从本次写入起计算的过期时长；为 <see langword="null"/> 时不设过期时间。</param>
    /// <param name="cancellationToken">取消令牌；取消等待不保证撤回已发送的写入。</param>
    /// <returns>表示写入操作的任务。</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="expiration"/> 不足一毫秒。
    /// </exception>
    Task SetAsync<TKey, TValue>(TKey key, TValue value, TimeSpan? expiration = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// 删除指定键；键不存在时不产生错误。
    /// </summary>
    /// <typeparam name="TKey">键的类型。</typeparam>
    /// <param name="key">要删除的非空键。</param>
    /// <param name="cancellationToken">取消令牌；取消等待不保证撤回已发送的删除。</param>
    /// <returns>表示删除操作的任务。</returns>
    Task RemoveAsync<TKey>(TKey key, CancellationToken cancellationToken = default);
}
