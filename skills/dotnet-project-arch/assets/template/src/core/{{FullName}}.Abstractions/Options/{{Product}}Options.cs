// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}};

/// <summary>
/// 指定 {{ProductDisplayName}} 各模块使用的提供程序类型。
/// </summary>
public sealed class {{Product}}Options
{
    /// <summary>
    /// 提供程序选项的配置节路径。
    /// </summary>
    public const string ConfigurationSectionName = "{{Product}}:Providers";

    /// <summary>
    /// 获取或设置缓存提供程序的类型。
    /// </summary>
    public CacheProviderType CacheProvider { get; set; } = CacheProviderType.Default;

    /// <summary>
    /// 获取或设置队列提供程序的类型。
    /// </summary>
    public QueueProviderType QueueProvider { get; set; } = QueueProviderType.Default;

    /// <summary>
    /// 获取或设置持久化提供程序的类型。
    /// </summary>
    public PersistenceProviderType PersistenceProvider { get; set; } = PersistenceProviderType.PostgreSql;

    /// <summary>
    /// 获取或设置文件存储提供程序的类型。
    /// </summary>
    public FileStorageProviderType FileStorageProvider { get; set; } = FileStorageProviderType.Local;

    /// <summary>
    /// 获取或设置对称加密提供程序的类型。
    /// </summary>
    public SymmetricEncryptionProviderType SymmetricEncryptionProvider { get; set; } = SymmetricEncryptionProviderType.Default;

    /// <summary>
    /// 获取或设置数据完整性提供程序的类型。
    /// </summary>
    public DataIntegrityProviderType DataIntegrityProvider { get; set; } = DataIntegrityProviderType.Default;
}
