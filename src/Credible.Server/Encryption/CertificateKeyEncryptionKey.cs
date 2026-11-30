using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Credible.Server.Encryption;

/// <summary>
/// A KEK from a certificate with an RSA private key: data keys are wrapped with RSA-OAEP (SHA-256).
/// </summary>
public sealed class CertificateKeyEncryptionKey : IKeyEncryptionKey
{
    private readonly RSA _rsa;

    /// <summary>
    /// Creates the KEK.
    /// </summary>
    /// <param name="certificate">The certificate, with its private key.</param>
    /// <exception cref="ArgumentException">The certificate has no RSA private key, or one shorter than
    /// <see cref="MinKeySize"/>.</exception>
    public CertificateKeyEncryptionKey(X509Certificate2 certificate)
    {
        if (Check(certificate) is { } error)
        {
            throw new ArgumentException(error, nameof(certificate));
        }

        _rsa = certificate.GetRSAPrivateKey()!;

        Id = "certificate:" + certificate.GetCertHashString(HashAlgorithmName.SHA256);
    }

    /// <summary>
    /// The smallest RSA key allowed, in bits.
    /// </summary>
    public const int MinKeySize = 2048;

    public string Id { get; }

    /// <summary>
    /// Checks that a certificate can be a KEK.
    /// </summary>
    /// <param name="certificate">The certificate, with its private key.</param>
    /// <returns>Why it can't, or null if it can.</returns>
    public static string? Check(X509Certificate2 certificate)
    {
        using var rsa = certificate.GetRSAPrivateKey();
        return rsa == null ? "The certificate must have an RSA key."
            : rsa.KeySize < MinKeySize
                ? $"The certificate's RSA key must have at least {MinKeySize} bits, not {rsa.KeySize}."
            : null;
    }

    public byte[] Wrap(byte[] key) => _rsa.Encrypt(key, RSAEncryptionPadding.OaepSHA256);

    public byte[] Unwrap(byte[] wrappedKey) => _rsa.Decrypt(wrappedKey, RSAEncryptionPadding.OaepSHA256);
}
