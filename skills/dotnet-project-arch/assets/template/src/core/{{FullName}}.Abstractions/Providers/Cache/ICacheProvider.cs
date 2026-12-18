// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 提供普通缓存及短期一次性数据的存储操作，不用于保存权威用量、审计或治理状态。
/// </summary>
/// <remarks>
/// 提供程序故障不视为缓存未命中；普通缓存由调用方决定是否回源，
/// 一次性数据的存储故障必须传播，不得回退本机存储或伪造消费成功。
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
    /// 原子消费指定键的值并删除记录，跨副本并发消费同一条记录时最多一个调用取得数据。
    /// </summary>
    /// <remarks>
    /// 适用于一次性消费，不得以独立的读取和删除操作拼接实现。
    /// 删除在返回值之前完成；反序列化失败或响应丢失不恢复数据，调用方不得假定能够重试领取。
    /// 存储故障必须抛出异常，不得当作未命中。
    /// </remarks>
    /// <typeparam name="TKey">键的类型，必须与写入时一致。</typeparam>
    /// <typeparam name="TValue">值的类型，必须与写入时兼容；需要区分未命中和值类型默认值时使用可空值类型。</typeparam>
    /// <param name="key">要取出并删除的非空键。</param>
    /// <param name="cancellationToken">取消令牌；取消等待不保证撤回已发送的取出并删除操作。</param>
    /// <returns>取出的值；键不存在、已过期或已被消费时返回 <see langword="default"/>。</returns>
    Task<TValue?> ConsumeAsync<TKey, TValue>(TKey key, CancellationToken cancellationToken = default);

    /// <summary>
    /// 仅在键不存在时原子写入值并设置过期时间，不覆盖已有值或改变其过期时间。
    /// </summary>
    /// <typeparam name="TKey">键的类型。</typeparam>
    /// <typeparam name="TValue">值的类型。</typeparam>
    /// <param name="key">要写入的非空键。</param>
    /// <param name="value">要缓存的非空值。</param>
    /// <param name="expiration">从本次写入起计算、不少于一毫秒的过期时长。</param>
    /// <param name="cancellationToken">取消令牌；取消等待不保证撤回已发送的写入。</param>
    /// <returns>写入成功返回 <see langword="true"/>；键已存在返回 <see langword="false"/>，存储故障抛出异常。</returns>
    /// <exception cref="ArgumentOutOfRangeException">过期时长不足一毫秒。</exception>
    Task<bool> TryAddAsync<TKey, TValue>(TKey key, TValue value, TimeSpan expiration, CancellationToken cancellationToken = default);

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
