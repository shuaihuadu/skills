// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Encryption;

/// <inheritdoc />
public sealed class AesGcmSymmetricEncryptionProvider(ISymmetricKeyManager keyManager) : ISymmetricEncryptionProvider
{
    private const byte FormatVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int CiphertextOffset = 1 + NonceSize + TagSize;

    /// <inheritdoc />
    public EncryptedPayload Encrypt(ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        ValidateAssociatedData(associatedData);
        string keyVersion = keyManager.ActiveVersion;
        using AesGcm aes = this.CreateCipher(keyVersion);
        byte[] envelope = new byte[checked(CiphertextOffset + plaintext.Length)];
        envelope[0] = FormatVersion;
        Span<byte> nonce = envelope.AsSpan(1, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        aes.Encrypt(nonce, plaintext, envelope.AsSpan(CiphertextOffset), envelope.AsSpan(1 + NonceSize, TagSize), associatedData);
        return new EncryptedPayload(keyVersion, envelope);
    }

    /// <inheritdoc />
    public byte[] Decrypt(ReadOnlySpan<byte> ciphertext, string keyVersion, ReadOnlySpan<byte> associatedData)
    {
        ValidateAssociatedData(associatedData);
        if (ciphertext.Length < CiphertextOffset || ciphertext[0] != FormatVersion)
        {
            throw new CryptographicException("Invalid encrypted payload format.");
        }

        using AesGcm aes = this.CreateCipher(keyVersion);
        byte[] plaintext = new byte[ciphertext.Length - CiphertextOffset];
        aes.Decrypt(ciphertext.Slice(1, NonceSize), ciphertext[CiphertextOffset..], ciphertext.Slice(1 + NonceSize, TagSize), plaintext, associatedData);
        return plaintext;
    }

    private AesGcm CreateCipher(string keyVersion)
    {
        byte[] key = keyManager.GetKey(keyVersion);
        try
        {
            if (key.Length != 32)
            {
                throw new CryptographicException("AES-256 requires a 32-byte key.");
            }

            return new AesGcm(key, TagSize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static void ValidateAssociatedData(ReadOnlySpan<byte> associatedData)
    {
        if (associatedData.IsEmpty)
        {
            throw new ArgumentException("Associated data is required.", nameof(associatedData));
        }
    }
}
