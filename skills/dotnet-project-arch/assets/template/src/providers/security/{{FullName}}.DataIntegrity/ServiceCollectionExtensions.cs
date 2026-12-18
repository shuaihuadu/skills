// Copyright (c) {{Company}}. All rights reserved.

namespace {{FullName}}.DataIntegrity;

internal static class ServiceCollectionExtensions
{
    internal static IServiceCollection AddHmacSha256Integrity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        IDataIntegrityProvider integrity = new HmacSha256IntegrityProvider(configuration);
        services.AddSingleton(integrity);
        return services;
    }
}
