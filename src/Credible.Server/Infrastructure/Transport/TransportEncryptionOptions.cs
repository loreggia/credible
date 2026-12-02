namespace Credible.Server.Infrastructure.Transport;

/// <summary>
/// Whether the sensitive values (<see cref="Credible.Shared.Transport.SensitiveAttribute"/>) may travel in plain text.
/// </summary>
public enum TransportEncryptionMode
{
    /// <summary>
    /// Sealed with a transport session, plain text without one, e.g. for curl or the API docs.
    /// </summary>
    Optional,

    /// <summary>
    /// Only sealed: requests without a session that would send or receive sensitive values are refused.
    /// </summary>
    Required,
}

/// <summary>
/// The transport encryption of sensitive values, see <see cref="Credible.Shared.Transport.TransportProtocol"/>.
/// </summary>
public class TransportEncryptionOptions
{
    public const string Section = "Credible:TransportEncryption";

    /// <summary>
    /// Whether the sensitive values may travel in plain text; <see cref="TransportEncryptionMode.Optional"/> in the
    /// Development environment, else <see cref="TransportEncryptionMode.Required"/>.
    /// </summary>
    public TransportEncryptionMode? Mode { get; set; }
}
