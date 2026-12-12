namespace {{FullName}};

/// <summary>指定支持的数据完整性提供程序。</summary>
public enum DataIntegrityProviderType
{
    /// <summary>使用默认的 HMAC-SHA256 实现。</summary>
    Default,

    /// <summary>使用 HMAC-SHA256 实现。</summary>
    HmacSha256,
}