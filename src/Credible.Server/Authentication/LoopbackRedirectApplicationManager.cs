using Credible.Shared;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Core;

namespace Credible.Server.Authentication;

/// <summary>
/// Accepts any port on a registered loopback redirect URI, as native apps listen on a free port of their own
/// (RFC 8252, section 7.3), e.g. the CLI's <c>credible login</c> on <c>http://127.0.0.1/callback</c>. Only for the IP
/// literals <c>127.0.0.1</c> and <c>[::1]</c> over http, and the rest of the URI must match exactly. Only for the CLI's
/// client: the admin UI's redirect URIs must match with their port, also on a server whose address is a loopback one.
/// </summary>
public class LoopbackRedirectApplicationManager<TApplication> : OpenIddictApplicationManager<TApplication>
    where TApplication : class
{
    public LoopbackRedirectApplicationManager(
        IOpenIddictApplicationCache<TApplication> cache,
        ILogger<OpenIddictApplicationManager<TApplication>> logger,
        IOptionsMonitor<OpenIddictCoreOptions> options,
        IOpenIddictApplicationStore<TApplication> store
    )
        : base(cache, logger, options, store) { }

    public override async ValueTask<bool> ValidateRedirectUriAsync(
        TApplication application,
        string uri,
        CancellationToken cancellationToken = default
    )
    {
        if (await base.ValidateRedirectUriAsync(application, uri, cancellationToken))
        {
            return true;
        }

        if (
            await GetClientIdAsync(application, cancellationToken) != SharedGlobals.CliClientId
            || !TryGetWithoutPort(uri, out var requested)
        )
        {
            return false;
        }

        foreach (var registered in await GetRedirectUrisAsync(application, cancellationToken))
        {
            if (
                TryGetWithoutPort(registered, out var candidate)
                && string.Equals(candidate, requested, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The URI without its port, if it's an http URI on an IP loopback address.
    /// </summary>
    private static bool TryGetWithoutPort(string value, out string withoutPort)
    {
        withoutPort = "";
        if (
            !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttp
            || uri.HostNameType is not (UriHostNameType.IPv4 or UriHostNameType.IPv6)
            || !uri.IsLoopback
            || !string.IsNullOrEmpty(uri.UserInfo)
        )
        {
            return false;
        }

        withoutPort = new UriBuilder(uri) { Port = -1 }
            .Uri
            .AbsoluteUri;
        return true;
    }
}
