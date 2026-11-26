using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure;
using Duende.IdentityModel.Client;
using Microsoft.Extensions.Logging.Abstractions;

namespace Credible.CLI.Tests.Infrastructure;

public class AuthenticationServiceTests
{
    [Test]
    [Arguments("", "secret")]
    [Arguments("id", "")]
    [Arguments("", "")]
    public async Task MissingCredentials_FailWithoutContactingTheServer(string clientId, string clientSecret)
    {
        var options = Microsoft.Extensions.Options.Options.Create(
            new AuthenticationOptions { ClientId = clientId, ClientSecret = clientSecret }
        );
        var service = new AuthenticationService(
            options,
            new UnreachableApiClient(),
            NullLogger<AuthenticationService>.Instance
        );

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    private sealed class UnreachableApiClient : IAuthenticationApiClient
    {
        public Task<DiscoveryDocumentResponse> GetDiscoveryDocumentAsync() =>
            throw new InvalidOperationException("The server must not be contacted.");

        public Task<TokenResponse> RequestClientCredentialsTokenAsync(ClientCredentialsTokenRequest request) =>
            throw new InvalidOperationException("The server must not be contacted.");
    }
}
