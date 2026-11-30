using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Credible.Server.Encryption;

public static class EncryptionServiceCollectionExtensions
{
    /// <summary>
    /// Adds the encryption of the sensitive data in the database (<see cref="EncryptionOptions"/>). The key ring has
    /// to be initialized on startup (<see cref="DataKeyRing.InitializeAsync"/>) before the data is read.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddCredibleEncryption(this IServiceCollection services)
    {
        services.AddOptions<EncryptionOptions>().BindConfiguration(EncryptionOptions.Section);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<KeyEncryptionKeys>();
        services.AddSingleton<DataKeyRing>();
        services.AddSingleton<ISecretProtector, SecretProtector>();
        services.AddScoped<ExistingDataEncryptor>();

        // the data protection key ring is encrypted with the KEK too
        services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp => new ConfigureOptions<KeyManagementOptions>(
            options =>
            {
                if (sp.GetRequiredService<KeyEncryptionKeys>().Current is { } kek)
                {
                    options.XmlEncryptor = new KeyRingXmlEncryptor(kek);
                }
            }
        ));

        return services;
    }
}
