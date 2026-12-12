namespace {{FullName}};

/// <summary>指定支持的对称加密提供程序。</summary>
public enum SymmetricEncryptionProviderType
{
    /// <summary>使用默认的 AES-GCM 实现。</summary>
    Default,

    /// <summary>使用 AES-GCM 实现。</summary>
    AesGcm,
}