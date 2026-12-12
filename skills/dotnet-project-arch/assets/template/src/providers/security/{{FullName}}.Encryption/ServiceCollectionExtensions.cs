namespace {{FullName}}.Encryption;

internal static class ServiceCollectionExtensions
{
    internal static IServiceCollection AddAesGcmEncryption(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        ISymmetricKeyManager keys = new ConfigurationSymmetricKeyManager(configuration);
        services.AddSingleton(keys);
        services.AddSingleton<ISymmetricEncryptionProvider, AesGcmSymmetricEncryptionProvider>();
        return services;
    }
}