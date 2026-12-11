// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Security;

/// <inheritdoc />
public sealed class ConfigurationSymmetricKeyManager(IConfiguration configuration) : ISymmetricKeyManager
{
    private readonly ConfigurationKeySet _keys = ConfigurationKeySet.Read(configuration.GetSection("{{Product}}:Encryption"), configuration);

    /// <inheritdoc />
    public string ActiveVersion => this._keys.ActiveVersion;

    /// <inheritdoc />
    public byte[] GetKey(string version)
    {
        ReadOnlySpan<byte> key = this._keys.GetKey(version);
        return key.IsEmpty ? throw new CryptographicException("The encryption key version is not available.") : key.ToArray();
    }
}
