// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Security;

/// <summary>
/// 注册 {{ProductDisplayName}} 宿主使用的生产安全组件。
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 先校验独立的加密与完整性密钥快照，再将它们作为单例供宿主在进程生命周期内复用。
    /// </summary>
    /// <param name="services">用于注册安全组件的服务集合。</param>
    /// <param name="configuration">提供外部密钥及版本映射的部署配置。</param>
    /// <exception cref="InvalidOperationException">必需的密钥配置缺失或无效。</exception>
    internal static void AddSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ISymmetricKeyManager encryptionKeys = new ConfigurationSymmetricKeyManager(configuration);
        IDataIntegrityProvider integrity = new HmacSha256IntegrityProvider(configuration);
        services.AddSingleton(encryptionKeys);
        services.AddSingleton(integrity);
        services.AddSingleton<ISymmetricEncryptionProvider, AesGcmSymmetricEncryptionProvider>();
        services.AddPasswordHashing();
    }

    /// <summary>
    /// 单独注册 Identity V3 密码哈希组件，不读取加密或完整性密钥，供只需生成或验证密码哈希的调用方使用。
    /// </summary>
    /// <param name="services">用于注册密码哈希组件的服务集合。</param>
    /// <returns>传入的服务集合。</returns>
    public static IServiceCollection AddPasswordHashing(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<PasswordHasherOptions>().Configure(options =>
        {
            options.CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3;
            options.IterationCount = 210_000;
        });
        services.AddSingleton(typeof(IPasswordHasher<>), typeof(PasswordHasher<>));
        return services;
    }
}
