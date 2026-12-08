using Credible.CLI.Api;
using Duende.IdentityModel.Client;

namespace Credible.CLI.Infrastructure;

public static class Discovery
{
    /// <summary>
    /// The server's discovery document; fails with <see cref="Globals.ExitCodes.ConnectionFailed"/> if it can't be read.
    /// </summary>
    public static async Task<DiscoveryDocumentResponse> GetAsync(
        IAuthenticationApiClient apiClient,
        CancellationToken cancellationToken = default
    )
    {
        var discoveryResponse = await apiClient.GetDiscoveryDocumentAsync(cancellationToken);
        if (discoveryResponse.IsError)
        {
            throw new CliException(
                Globals.ExitCodes.ConnectionFailed,
                logMessage: true,
                $"Could not connect to the authentication endpoint: {discoveryResponse.Error}",
                discoveryResponse.Exception
            );
        }

        return discoveryResponse;
    }
}
