// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.DataIntegrity;

/// <inheritdoc />
public sealed class HmacSha256IntegrityProvider(IConfiguration configuration) : IDataIntegrityProvider
{
    private readonly ConfigurationKeySet _keys = ConfigurationKeySet.Read(configuration.GetSection("{{Product}}:Security:Integrity"));

    /// <inheritdoc />
    public string ActiveVersion => this._keys.ActiveVersion;

    /// <inheritdoc />
    public byte[] Sign(ReadOnlySpan<byte> message, string keyVersion)
    {
        if (!string.Equals(keyVersion, this.ActiveVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("New signatures must use the active integrity key version.");
        }

        return HMACSHA256.HashData(this._keys.GetKey(keyVersion), message);
    }

    /// <inheritdoc />
    public bool Verify(ReadOnlySpan<byte> message, string keyVersion, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != HMACSHA256.HashSizeInBytes)
        {
            return false;
        }

        ReadOnlySpan<byte> key = this._keys.GetKey(keyVersion);

        if (key.IsEmpty)
        {
            return false;
        }

        Span<byte> expected = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(key, message, expected);
        return CryptographicOperations.FixedTimeEquals(expected, signature);
    }
}
