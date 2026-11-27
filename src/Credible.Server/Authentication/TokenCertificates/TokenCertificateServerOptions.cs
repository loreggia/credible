using Credible.Server.DataAccess.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;

namespace Credible.Server.Authentication.TokenCertificates;

/// <summary>
/// Adds the generated token certificates to OpenIddict's server options, with the algorithms OpenIddict uses for RSA
/// certificates. OpenIddict then signs and encrypts with the valid one that expires last, and accepts all of them.
/// </summary>
public sealed class TokenCertificateServerOptions : IConfigureOptions<OpenIddictServerOptions>
{
    private readonly TokenCertificateStore _store;

    /// <summary>
    /// Creates the configuration.
    /// </summary>
    /// <param name="store">The generated certificates.</param>
    public TokenCertificateServerOptions(TokenCertificateStore store)
    {
        _store = store;
    }

    public void Configure(OpenIddictServerOptions options)
    {
        foreach (var certificate in _store.GetCertificates(TokenCertificateUsage.Signing))
        {
            options.SigningCredentials.Add(
                new SigningCredentials(new X509SecurityKey(certificate), SecurityAlgorithms.RsaSha256)
            );
        }

        foreach (var certificate in _store.GetCertificates(TokenCertificateUsage.Encryption))
        {
            options.EncryptionCredentials.Add(
                new EncryptingCredentials(
                    new X509SecurityKey(certificate),
                    SecurityAlgorithms.RsaOAEP,
                    SecurityAlgorithms.Aes256CbcHmacSha512
                )
            );
        }
    }
}
