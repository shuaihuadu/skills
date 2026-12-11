// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 使用带关联数据的认证加密保护可恢复的凭据。
/// </summary>
public interface ISymmetricEncryptionProvider
{
    /// <summary>
    /// 使用活动密钥加密数据，并返回需要与密文一同持久化的密钥版本。
    /// </summary>
    /// <param name="plaintext">明文数据。</param>
    /// <param name="associatedData">由调用方根据可信记录身份和用途构造的非空关联数据。</param>
    /// <returns>密钥版本及带认证标签的二进制密文。</returns>
    EncryptedPayload Encrypt(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData);

    /// <summary>
    /// 使用记录保存的密钥版本及可信关联数据验证并解密；验证失败时不返回明文。
    /// </summary>
    /// <param name="ciphertext">受保护的二进制密文。</param>
    /// <param name="keyVersion">与密文一同持久化的密钥版本。</param>
    /// <param name="associatedData">由调用方根据可信记录重建的非空关联数据。</param>
    /// <returns>通过认证的明文数据。</returns>
    byte[] Decrypt(ReadOnlySpan<byte> ciphertext, string keyVersion, ReadOnlySpan<byte> associatedData);
}
