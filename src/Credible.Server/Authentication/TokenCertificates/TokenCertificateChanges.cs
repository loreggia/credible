using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using OpenIddict.Server;
using OpenIddict.Validation;

namespace Credible.Server.Authentication.TokenCertificates;

/// <summary>
/// Signals that the generated token certificates changed, so that OpenIddict's server and validation options are
/// rebuilt with them. OpenIddict reads its options per request, so the new certificates are used right away.
/// </summary>
public sealed class TokenCertificateChanges
{
    private CancellationTokenSource _server = new();
    private CancellationTokenSource _validation = new();

    /// <summary>
    /// Rebuilds the server options, then the validation options, which copy the server's certificates.
    /// </summary>
    public void Notify()
    {
        Interlocked.Exchange(ref _server, new CancellationTokenSource()).Cancel();
        Interlocked.Exchange(ref _validation, new CancellationTokenSource()).Cancel();
    }

    internal IChangeToken GetServerToken() => new CancellationChangeToken(_server.Token);

    internal IChangeToken GetValidationToken() => new CancellationChangeToken(_validation.Token);

    /// <summary>
    /// The change token for the server options.
    /// </summary>
    public sealed class ServerSource : IOptionsChangeTokenSource<OpenIddictServerOptions>
    {
        private readonly TokenCertificateChanges _changes;

        /// <summary>
        /// Creates the source.
        /// </summary>
        /// <param name="changes">The changes to signal.</param>
        public ServerSource(TokenCertificateChanges changes)
        {
            _changes = changes;
        }

        public string Name => Options.DefaultName;

        public IChangeToken GetChangeToken() => _changes.GetServerToken();
    }

    /// <summary>
    /// The change token for the validation options.
    /// </summary>
    public sealed class ValidationSource : IOptionsChangeTokenSource<OpenIddictValidationOptions>
    {
        private readonly TokenCertificateChanges _changes;

        /// <summary>
        /// Creates the source.
        /// </summary>
        /// <param name="changes">The changes to signal.</param>
        public ValidationSource(TokenCertificateChanges changes)
        {
            _changes = changes;
        }

        public string Name => Options.DefaultName;

        public IChangeToken GetChangeToken() => _changes.GetValidationToken();
    }
}
