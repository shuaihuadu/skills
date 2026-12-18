// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.Encryption;

internal static class ServiceCollectionExtensions
{
    internal static IServiceCollection AddAesGcmEncryption(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        ISymmetricKeyManager encryptionKeys = new ConfigurationSymmetricKeyManager(configuration);
        services.AddSingleton(encryptionKeys);
        services.AddSingleton<ISymmetricEncryptionProvider, AesGcmSymmetricEncryptionProvider>();
        return services;
    }
}
