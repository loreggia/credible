namespace Credible.Shared.Models.Secrets;

/// <summary>
/// What a secret holds. It's set when the secret is created and can't be changed.
/// </summary>
public enum SecretKind
{
    /// <summary>
    /// A text value, e.g. a password or a connection string.
    /// </summary>
    Value = 0,

    /// <summary>
    /// A file, e.g. a certificate.
    /// </summary>
    File = 1,
}
