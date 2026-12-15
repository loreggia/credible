using System.Collections.Concurrent;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Credible.Server.Authentication.Federation;

/// <summary>
/// The signing keys of the federated issuers, from their OpenID configuration
/// (<c>{issuer}/.well-known/openid-configuration</c> and its JSON Web Key Set), cached per issuer. A token whose key isn't
/// in the cached set makes the cache fetch the keys again right away (at most every <see cref="MinRefreshInterval"/>),
/// so an issuer's key rotation is picked up.
/// </summary>
public sealed class FederatedIssuerKeys
{
    /// <summary>
    /// The name of the <see cref="HttpClient"/> that fetches the issuers' documents.
    /// </summary>
    public const string HttpClientName = "Credible.Federation";

    /// <summary>
    /// How long the keys of an issuer are used before they are fetched again.
    /// </summary>
    public static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);

    /// <summary>
    /// How often an unknown key may make the keys of an issuer be fetched again.
    /// </summary>
    public static readonly TimeSpan MinRefreshInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long fetching an issuer's document may take.
    /// </summary>
    public static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly IHttpClientFactory _httpClientFactory;

    // one per issuer, so a slow issuer doesn't hold up the others
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);
    private readonly TimeProvider _timeProvider;

    public FederatedIssuerKeys(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Gets the signing keys of an issuer, which must be an allowed issuer (<see cref="FederatedIssuerPolicy"/>).
    /// </summary>
    /// <param name="issuer">The issuer.</param>
    /// <param name="refresh">Whether to fetch the keys again (a token's key wasn't found), unless they were fetched
    /// less than <see cref="MinRefreshInterval"/> ago.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="InvalidOperationException">The issuer's configuration couldn't be fetched, or is for another
    /// issuer.</exception>
    public async Task<ICollection<SecurityKey>> GetSigningKeysAsync(
        string issuer,
        bool refresh,
        CancellationToken cancellationToken
    )
    {
        if (_entries.TryGetValue(issuer, out var entry) && !IsStale(entry, refresh))
        {
            return entry.Keys;
        }

        var issuerLock = _locks.GetOrAdd(issuer, _ => new SemaphoreSlim(1, 1));
        await issuerLock.WaitAsync(cancellationToken);
        try
        {
            // another request may have fetched them meanwhile
            if (_entries.TryGetValue(issuer, out entry) && !IsStale(entry, refresh))
            {
                return entry.Keys;
            }

            var configuration = await FetchAsync(issuer, cancellationToken);
            entry = new Entry(configuration.SigningKeys, _timeProvider.GetUtcNow());
            _entries[issuer] = entry;
            return entry.Keys;
        }
        finally
        {
            issuerLock.Release();
        }
    }

    private bool IsStale(Entry entry, bool refresh)
    {
        var age = _timeProvider.GetUtcNow() - entry.FetchedAt;
        return age >= CacheDuration || (refresh && age >= MinRefreshInterval);
    }

    private async Task<OpenIdConnectConfiguration> FetchAsync(string issuer, CancellationToken cancellationToken)
    {
        var address = $"{issuer.TrimEnd('/')}/.well-known/openid-configuration";
        var retriever = new HttpDocumentRetriever(_httpClientFactory.CreateClient(HttpClientName))
        {
            RequireHttps = true,
        };

        OpenIdConnectConfiguration configuration;
        try
        {
            configuration = await OpenIdConnectConfigurationRetriever.GetAsync(address, retriever, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // e.g. unreachable, timed out (a TaskCanceledException), not https, or not a valid document
            throw new InvalidOperationException($"The OpenID configuration of {issuer} couldn't be fetched.", ex);
        }

        if (!string.Equals(configuration.Issuer?.TrimEnd('/'), issuer.TrimEnd('/'), StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The OpenID configuration at {address} is for the issuer {configuration.Issuer}, not {issuer}."
            );
        }

        return configuration;
    }

    private sealed record Entry(ICollection<SecurityKey> Keys, DateTimeOffset FetchedAt);
}
