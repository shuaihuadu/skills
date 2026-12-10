namespace {{FullName}};

/// <summary>
/// 需要一同持久化的认证密文及其密钥版本。
/// </summary>
/// <param name="keyVersion">加密使用的密钥版本。</param>
/// <param name="ciphertext">带认证标签的二进制密文。</param>
public sealed class EncryptedPayload(string keyVersion, byte[] ciphertext)
{
    /// <summary>
    /// 加密使用的密钥版本。
    /// </summary>
    public string KeyVersion { get; } = keyVersion;

    /// <summary>
    /// 带认证标签的二进制密文，由调用方持有。
    /// </summary>
    public byte[] Ciphertext { get; } = ciphertext;
}