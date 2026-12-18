// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Cache.Redis;

/// <inheritdoc />
public sealed class RedisCacheProvider(
    [FromKeyedServices(RedisCacheOptions.ConfigurationSectionName)] IConnectionMultiplexer connection,
    IOptions<RedisCacheOptions> options) : ICacheProvider
{
    private const string KeyPrefix = "{{ProductLower}}:cache:";

    /// <inheritdoc />
    public async Task<TValue?> GetAsync<TKey, TValue>(TKey key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RedisKey redisKey = CreateRedisKey(key);
        RedisValue value = await connection.GetDatabase(options.Value.Database).StringGetAsync(redisKey)
            .WaitAsync(cancellationToken).ConfigureAwait(false);

        return value.IsNull ? default : JsonSerializer.Deserialize<TValue>(value.ToString());
    }

    /// <inheritdoc />
    public async Task<TValue?> ConsumeAsync<TKey, TValue>(TKey key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RedisKey redisKey = CreateRedisKey(key);
        RedisValue value = await connection.GetDatabase(options.Value.Database).StringGetDeleteAsync(redisKey)
            .WaitAsync(cancellationToken).ConfigureAwait(false);

        return value.IsNull ? default : JsonSerializer.Deserialize<TValue>(value.ToString());
    }

    /// <inheritdoc />
    public async Task<bool> TryAddAsync<TKey, TValue>(TKey key, TValue value, TimeSpan expiration, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfLessThan(expiration, TimeSpan.FromMilliseconds(1));
        RedisKey redisKey = CreateRedisKey(key);
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(value);

        return await connection.GetDatabase(options.Value.Database).StringSetAsync(redisKey, payload, expiry: new Expiration(expiration), when: When.NotExists)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetAsync<TKey, TValue>(TKey key, TValue value, TimeSpan? expiration = default, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(value);
        if (expiration is { } explicitExpiration)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(explicitExpiration, TimeSpan.FromMilliseconds(1), nameof(expiration));
        }

        RedisKey redisKey = CreateRedisKey(key);
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(value);
        Expiration redisExpiration = expiration is { } duration ? new Expiration(duration) : Expiration.Default;

        // 值和过期时间必须作为同一个 Redis 命令提交，避免写入成功但未设置过期时间。
        await connection.GetDatabase(options.Value.Database).StringSetAsync(redisKey, payload, expiry: redisExpiration)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RemoveAsync<TKey>(TKey key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RedisKey redisKey = CreateRedisKey(key);

        await connection.GetDatabase(options.Value.Database).KeyDeleteAsync(redisKey)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static RedisKey CreateRedisKey<TKey>(TKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        // 将键类型和内容一起哈希，区分 JSON 表示相同的不同键类型，并限制 Redis 键长度。
        byte[] keyBytes = JsonSerializer.SerializeToUtf8Bytes(new { Type = typeof(TKey).AssemblyQualifiedName, Key = key });
        return KeyPrefix + Convert.ToHexString(SHA256.HashData(keyBytes));
    }
}
