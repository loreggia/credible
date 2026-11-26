using System.Security.Cryptography.X509Certificates;

namespace Credible.Server.Authentication;

/// <summary>
/// A certificate for signing or encrypting the tokens issued by the server: a PFX file (<see cref="Path"/>) or a
/// certificate in the certificate store (<see cref="Thumbprint"/>).
/// </summary>
public class CertificateOptions
{
    /// <summary>
    /// The path of a PFX (PKCS #12) file with the certificate and its private key.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// The password of the PFX file, if it has one.
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// The thumbprint of a certificate with a private key in the "My" (personal) certificate store.
    /// </summary>
    public string? Thumbprint { get; set; }

    /// <summary>
    /// The certificate store to look up <see cref="Thumbprint"/> in.
    /// </summary>
    public StoreLocation StoreLocation { get; set; } = StoreLocation.CurrentUser;

    /// <summary>
    /// Whether a certificate is configured.
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Path) || !string.IsNullOrWhiteSpace(Thumbprint);
}
