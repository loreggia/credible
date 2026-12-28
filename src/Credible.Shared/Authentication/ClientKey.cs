using System.Globalization;
using System.Numerics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Credible.Shared.Resources;
using Microsoft.IdentityModel.Tokens;

namespace Credible.Shared.Authentication;

/// <summary>
/// A client's key for authenticating with a client assertion (<c>private_key_jwt</c>): an ECDSA P-256 key (ES256) or an
/// RSA key of at least 2048 bits (RS256). Holds the private key on the client's side and only the public key on the
/// server's. Reads keys from PEM or JWK and enforces which keys are accepted; JWTs and JWKs themselves are handled by
/// Microsoft.IdentityModel.
/// </summary>
[UnsupportedOSPlatform("browser")]
public sealed class ClientKey : IDisposable
{
    /// <summary>
    /// The algorithm for ECDSA P-256 keys.
    /// </summary>
    public const string EcdsaAlgorithm = SecurityAlgorithms.EcdsaSha256;

    /// <summary>
    /// The algorithm for RSA keys.
    /// </summary>
    public const string RsaAlgorithm = SecurityAlgorithms.RsaSha256;

    /// <summary>
    /// The smallest RSA key size accepted, in bits.
    /// </summary>
    public const int MinRsaKeySize = 2048;

    private const string P256Oid = "1.2.840.10045.3.1.7";

    // signature providers are cached per key material by default, which would hand out a disposed key when the same
    // key is read again after a ClientKey holding it was disposed
    private static readonly CryptoProviderFactory UncachedCryptoProviders = new() { CacheSignatureProviders = false };

    private readonly AsymmetricAlgorithm _algorithm;
    private readonly ECDsa? _publicEcdsa;
    private readonly SecurityKey _publicKey;

    private ClientKey(ECDsa ecdsa, bool hasPrivateKey)
    {
        _algorithm = ecdsa;
        HasPrivateKey = hasPrivateKey;
        Algorithm = EcdsaAlgorithm;
        _publicEcdsa = ECDsa.Create(ecdsa.ExportParameters(includePrivateParameters: false));
        _publicKey = new ECDsaSecurityKey(_publicEcdsa);
        SecurityKey = new ECDsaSecurityKey(ecdsa);
        Thumbprint = Initialize();
    }

    private ClientKey(RSA rsa, bool hasPrivateKey)
    {
        _algorithm = rsa;
        HasPrivateKey = hasPrivateKey;
        Algorithm = RsaAlgorithm;
        _publicKey = new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: false));
        SecurityKey = new RsaSecurityKey(rsa);
        Thumbprint = Initialize();
    }

    /// <summary>
    /// The JWS algorithm the key signs with: <see cref="EcdsaAlgorithm"/> or <see cref="RsaAlgorithm"/>.
    /// </summary>
    public string Algorithm { get; }

    /// <summary>
    /// Whether the key includes the private key, so it can sign.
    /// </summary>
    public bool HasPrivateKey { get; }

    /// <summary>
    /// The key's JWK thumbprint (RFC 7638, SHA-256, base64url), used as its key ID (<c>kid</c>).
    /// </summary>
    public string Thumbprint { get; }

    /// <summary>
    /// The key for signing and validating tokens, with <see cref="Thumbprint"/> as its key ID; it has the private key
    /// when <see cref="HasPrivateKey"/> is true.
    /// </summary>
    public SecurityKey SecurityKey { get; }

    /// <summary>
    /// Creates a new ECDSA P-256 key pair.
    /// </summary>
    public static ClientKey Generate()
    {
        return new ClientKey(ECDsa.Create(ECCurve.NamedCurves.nistP256), hasPrivateKey: true);
    }

    /// <summary>
    /// Reads a key from PEM: a private key (PKCS#8, SEC 1 or PKCS#1) or a public key (SubjectPublicKeyInfo or PKCS#1).
    /// </summary>
    /// <param name="pem">The PEM text.</param>
    /// <exception cref="FormatException">The text isn't a supported, unencrypted key.</exception>
    public static ClientKey ImportPem(string pem)
    {
        ArgumentNullException.ThrowIfNull(pem);

        // OpenSSL writes the curve as an EC PARAMETERS block before an EC private key unless told not to
        var offset = 0;
        string label;
        while (true)
        {
            if (!PemEncoding.TryFind(pem.AsSpan(offset), out var fields))
            {
                throw new FormatException(offset == 0 ? ClientKeyTexts.NotPem : ClientKeyTexts.PemWithoutKey);
            }

            label = pem.AsSpan(offset)[fields.Label].ToString();
            var location = fields.Location.GetOffsetAndLength(pem.Length - offset);
            if (label != "EC PARAMETERS")
            {
                pem = pem.Substring(offset + location.Offset, location.Length);
                break;
            }

            offset += location.Offset + location.Length;
        }

        var hasPrivateKey = label switch
        {
            "PRIVATE KEY" or "EC PRIVATE KEY" or "RSA PRIVATE KEY" => true,
            "PUBLIC KEY" or "RSA PUBLIC KEY" => false,
            "ENCRYPTED PRIVATE KEY" => throw new FormatException(ClientKeyTexts.Encrypted),
            _ => throw new FormatException(
                string.Format(CultureInfo.CurrentCulture, ClientKeyTexts.PemTypeUnsupported, label)
            ),
        };

        var ecdsa = ECDsa.Create();
        try
        {
            ecdsa.ImportFromPem(pem);
            return FromEcdsa(ecdsa, hasPrivateKey);
        }
        // an RSA-only label (e.g. RSA PRIVATE KEY) is an ArgumentException, an RSA key in PKCS#8 a CryptographicException
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            ecdsa.Dispose();
        }

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
            return FromRsa(rsa, hasPrivateKey);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            rsa.Dispose();
        }

        throw new FormatException(ClientKeyTexts.NotEcdsaOrRsa);
    }

    /// <summary>
    /// Reads a key from a JSON Web Key (RFC 7517): a public key, or an ECDSA private key.
    /// </summary>
    /// <param name="json">The JWK as JSON.</param>
    /// <exception cref="FormatException">The JSON isn't a supported key.</exception>
    public static ClientKey ImportJsonWebKey(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonWebKey jwk;
        try
        {
            jwk = JsonWebKey.Create(json);
        }
        catch (ArgumentException ex)
        {
            throw new FormatException(ClientKeyTexts.JwkInvalid, ex);
        }

        var hasPrivateKey = !string.IsNullOrEmpty(jwk.D);
        try
        {
            switch (jwk.Kty)
            {
                case JsonWebAlgorithmsKeyTypes.EllipticCurve:
                    if (jwk.Crv != JsonWebKeyECTypes.P256)
                    {
                        throw new FormatException(ClientKeyTexts.CurveUnsupported);
                    }

                    var parameters = new ECParameters
                    {
                        Curve = ECCurve.NamedCurves.nistP256,
                        Q = new ECPoint { X = Decode(jwk.X, "x"), Y = Decode(jwk.Y, "y") },
                        D = hasPrivateKey ? Decode(jwk.D, "d") : null,
                    };
                    return FromEcdsa(ECDsa.Create(parameters), hasPrivateKey);

                case JsonWebAlgorithmsKeyTypes.RSA:
                    if (hasPrivateKey)
                    {
                        throw new FormatException(ClientKeyTexts.JwkRsaPrivate);
                    }

                    var modulus = Decode(jwk.N, "n");
                    if (modulus[0] == 0)
                    {
                        // RFC 7518 forbids them, and they would change the key's size and thumbprint
                        throw new FormatException(ClientKeyTexts.JwkLeadingZeros);
                    }

                    // checked before the key is created: OpenSSL refuses some invalid exponents itself, with a
                    // message that doesn't say why
                    var exponent = Decode(jwk.E, "e");
                    CheckExponent(exponent);

                    return FromRsa(
                        RSA.Create(new RSAParameters { Modulus = modulus, Exponent = exponent }),
                        hasPrivateKey: false
                    );

                default:
                    throw new FormatException(
                        string.Format(CultureInfo.CurrentCulture, ClientKeyTexts.JwkTypeUnsupported, jwk.Kty)
                    );
            }
        }
        catch (CryptographicException ex)
        {
            throw new FormatException(ClientKeyTexts.JwkKeyInvalid, ex);
        }
    }

    /// <summary>
    /// Reads a key from text that is either PEM or a JSON Web Key.
    /// </summary>
    /// <param name="text">The key as PEM or as JWK JSON.</param>
    /// <exception cref="FormatException">The text isn't a supported key.</exception>
    public static ClientKey Import(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.TrimStart().StartsWith('{') ? ImportJsonWebKey(text) : ImportPem(text);
    }

    /// <summary>
    /// Exports the private key as PKCS#8 PEM.
    /// </summary>
    /// <exception cref="InvalidOperationException">The key has no private key.</exception>
    public string ExportPrivateKeyPem()
    {
        if (!HasPrivateKey)
        {
            throw new InvalidOperationException("The key has no private key.");
        }

        return _algorithm.ExportPkcs8PrivateKeyPem();
    }

    /// <summary>
    /// Exports the public key as SubjectPublicKeyInfo PEM.
    /// </summary>
    public string ExportPublicKeyPem()
    {
        return _algorithm.ExportSubjectPublicKeyInfoPem();
    }

    /// <summary>
    /// Exports the public key as a JSON Web Key, with its thumbprint as <c>kid</c>, its algorithm and the use <c>sig</c>.
    /// </summary>
    public JsonWebKey ToPublicJsonWebKey()
    {
        var jwk = JsonWebKeyConverter.ConvertFromSecurityKey(_publicKey);
        jwk.Kid = Thumbprint;
        jwk.Alg = Algorithm;
        jwk.Use = JsonWebKeyUseNames.Sig;
        return jwk;
    }

    /// <summary>
    /// Creates the credentials to sign tokens with the private key.
    /// </summary>
    /// <exception cref="InvalidOperationException">The key has no private key.</exception>
    public SigningCredentials CreateSigningCredentials()
    {
        if (!HasPrivateKey)
        {
            throw new InvalidOperationException("The key has no private key, so it can't sign.");
        }

        return new SigningCredentials(SecurityKey, Algorithm);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _algorithm.Dispose();
        _publicEcdsa?.Dispose();
    }

    private string Initialize()
    {
        // the converted key is public only (the converter would export the private parameters too)
        var thumbprint = Base64UrlEncoder.Encode(
            JsonWebKeyConverter.ConvertFromSecurityKey(_publicKey).ComputeJwkThumbprint()
        );

        foreach (var key in new[] { _publicKey, SecurityKey })
        {
            key.KeyId = thumbprint;
            key.CryptoProviderFactory = UncachedCryptoProviders;
        }

        return thumbprint;
    }

    private static ClientKey FromEcdsa(ECDsa ecdsa, bool hasPrivateKey)
    {
        var curve = ecdsa.ExportParameters(includePrivateParameters: false).Curve;
        if (curve.Oid?.Value != P256Oid && curve.Oid?.FriendlyName is not ("nistP256" or "ECDSA_P256"))
        {
            ecdsa.Dispose();
            throw new FormatException(ClientKeyTexts.CurveUnsupported);
        }

        return new ClientKey(ecdsa, hasPrivateKey);
    }

    private static ClientKey FromRsa(RSA rsa, bool hasPrivateKey)
    {
        // the size of the modulus itself: KeySize counts leading zero bytes
        var parameters = rsa.ExportParameters(includePrivateParameters: false);
        var size = new BigInteger(parameters.Modulus, isUnsigned: true, isBigEndian: true).GetBitLength();
        if (size < MinRsaKeySize)
        {
            rsa.Dispose();
            throw new FormatException(
                string.Format(CultureInfo.CurrentCulture, ClientKeyTexts.RsaTooSmall, MinRsaKeySize, size)
            );
        }

        try
        {
            CheckExponent(parameters.Exponent!);
        }
        catch (FormatException)
        {
            rsa.Dispose();
            throw;
        }

        return new ClientKey(rsa, hasPrivateKey);
    }

    /// <summary>
    /// Refuses an RSA public exponent that is even or less than 3.
    /// </summary>
    /// <param name="exponent">The exponent as an unsigned big-endian integer.</param>
    private static void CheckExponent(byte[] exponent)
    {
        // e = 1 would make every message its own signature
        var value = new BigInteger(exponent, isUnsigned: true, isBigEndian: true);
        if (value < 3 || value.IsEven)
        {
            throw new FormatException(ClientKeyTexts.RsaExponentInvalid);
        }
    }

    private static byte[] Decode(string? value, string name)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new FormatException(string.Format(CultureInfo.CurrentCulture, ClientKeyTexts.JwkMissing, name));
        }

        try
        {
            return Base64UrlEncoder.DecodeBytes(value);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            throw new FormatException(
                string.Format(CultureInfo.CurrentCulture, ClientKeyTexts.JwkBase64Invalid, name),
                ex
            );
        }
    }
}
