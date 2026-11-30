using Credible.Server.Authentication;
using Microsoft.Extensions.Options;

namespace Credible.Server.Encryption;

/// <summary>
/// The configured KEKs (<see cref="EncryptionOptions"/>): the current one, which wraps the data keys, and the previous
/// one, which only unwraps what's wrapped again with the current one on startup.
/// </summary>
public sealed class KeyEncryptionKeys
{
    /// <summary>
    /// Loads the configured KEKs.
    /// </summary>
    /// <param name="options">The configuration.</param>
    /// <exception cref="OptionsValidationException">The configuration is invalid, or a certificate can't be
    /// loaded.</exception>
    public KeyEncryptionKeys(IOptions<EncryptionOptions> options)
    {
        var value = options.Value;
        var hasCertificate = value.Certificate.IsConfigured;
        var hasKey = !string.IsNullOrWhiteSpace(value.Key);

        if (hasCertificate && hasKey)
        {
            throw Invalid(EncryptionOptions.Section, "Set either Certificate or Key, not both.");
        }

        if (hasCertificate)
        {
            Current = FromCertificate(value.Certificate, $"{EncryptionOptions.Section}:Certificate");
        }
        else if (hasKey)
        {
            Current = FromKey(value.Key!, $"{EncryptionOptions.Section}:Key");
        }

        var hasPreviousCertificate = value.PreviousCertificate.IsConfigured;
        var hasPreviousKey = !string.IsNullOrWhiteSpace(value.PreviousKey);

        if (hasPreviousCertificate && hasPreviousKey)
        {
            throw Invalid(EncryptionOptions.Section, "Set either PreviousCertificate or PreviousKey, not both.");
        }

        if (hasPreviousCertificate)
        {
            PreviousSetting = $"{EncryptionOptions.Section}:PreviousCertificate";
            Previous = FromCertificate(value.PreviousCertificate, PreviousSetting);
        }
        else if (hasPreviousKey)
        {
            PreviousSetting = $"{EncryptionOptions.Section}:PreviousKey";
            Previous = FromKey(value.PreviousKey!, PreviousSetting);
        }

        if (Previous != null && Current == null)
        {
            throw Invalid(PreviousSetting!, "A previous KEK is only used together with a current one.");
        }

        if (Previous != null && Previous.Id == Current!.Id)
        {
            throw Invalid(PreviousSetting!, "The previous KEK is the current one.");
        }
    }

    /// <summary>
    /// The KEK that wraps new data keys, or null if none is configured: the data is stored unencrypted.
    /// </summary>
    public IKeyEncryptionKey? Current { get; }

    /// <summary>
    /// The KEK used before <see cref="Current"/>, or null.
    /// </summary>
    public IKeyEncryptionKey? Previous { get; }

    /// <summary>
    /// The setting that configures <see cref="Previous"/>, e.g. <c>Credible:Encryption:PreviousKey</c>.
    /// </summary>
    public string? PreviousSetting { get; }

    /// <summary>
    /// Finds a configured KEK, current or previous.
    /// </summary>
    /// <param name="id">The KEK's <see cref="IKeyEncryptionKey.Id"/>.</param>
    /// <returns>The KEK, or null if it isn't configured.</returns>
    public IKeyEncryptionKey? Find(string id) =>
        Current?.Id == id ? Current
        : Previous?.Id == id ? Previous
        : null;

    private static IKeyEncryptionKey FromCertificate(CertificateOptions options, string name)
    {
        var certificate = CertificateLoader.Load(options, name);
        if (CertificateKeyEncryptionKey.Check(certificate) is { } error)
        {
            certificate.Dispose();
            throw Invalid(name, error);
        }

        return new CertificateKeyEncryptionKey(certificate);
    }

    private static SymmetricKeyEncryptionKey FromKey(string key, string name) =>
        SymmetricKeyEncryptionKey.Parse(key)
        ?? throw Invalid(
            name,
            $"The key must be {SymmetricKeyEncryptionKey.KeySize * 8} random bits, base64 encoded (e.g. from "
                + "'openssl rand -base64 32')."
        );

    private static OptionsValidationException Invalid(string name, string message) =>
        new(name, typeof(EncryptionOptions), [$"{name}: {message}"]);
}
