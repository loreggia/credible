using Credible.Server.Authentication;

namespace Credible.Server.Encryption;

/// <summary>
/// The key-encryption key (KEK) that protects the sensitive data in the database: the secret values and files, the
/// sensitive runtime settings, the private keys of the generated token certificates and the data protection key ring.
/// It's kept outside the database: either a certificate (<see cref="Certificate"/>) or a key (<see cref="Key"/>), not
/// both. Without one the data is stored unencrypted, with a warning on startup.
/// </summary>
public class EncryptionOptions
{
    public const string Section = "Credible:Encryption";

    /// <summary>
    /// A certificate with an RSA private key: a PFX file or a certificate in the certificate store.
    /// </summary>
    public CertificateOptions Certificate { get; set; } = new();

    /// <summary>
    /// A random 256-bit key, base64 encoded, e.g. from <c>openssl rand -base64 32</c>. Best set as an environment
    /// variable (<c>Credible__Encryption__Key</c>) or from a secret store, not in a configuration file.
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// The certificate used before the current KEK, for rotating it: on startup, everything it wraps is wrapped again
    /// with the current KEK, after which it can be removed. Either this or <see cref="PreviousKey"/>, whatever the kind
    /// of the current KEK.
    /// </summary>
    public CertificateOptions PreviousCertificate { get; set; } = new();

    /// <summary>
    /// The key used before the current KEK, like <see cref="PreviousCertificate"/>.
    /// </summary>
    public string? PreviousKey { get; set; }

    /// <summary>
    /// Whether a KEK is configured.
    /// </summary>
    public bool IsConfigured => Certificate.IsConfigured || !string.IsNullOrWhiteSpace(Key);
}
