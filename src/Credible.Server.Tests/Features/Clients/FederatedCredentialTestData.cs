using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;

namespace Credible.Server.Tests.Features.Clients;

/// <summary>
/// Requests for the tests of federated credentials.
/// </summary>
internal static class FederatedCredentialTestData
{
    public const string GitHubIssuer = "https://token.actions.githubusercontent.com";
    public const string Audience = "https://credible.test/";
    public const string MainSubject = "repo:org/repo:ref:refs/heads/main";

    public static SaveFederatedCredentialRequest GitHub(
        string clientId,
        string subject = MainSubject,
        Guid? uid = null,
        string name = "Main branch",
        IReadOnlyDictionary<string, string>? claimConditions = null,
        string issuer = GitHubIssuer
    ) => new(clientId, uid, name, FederatedProvider.GitHub, issuer, Audience, subject, claimConditions);

    public static async Task<string> CreateClientAsync(IServiceProvider services, string name = "Test")
    {
        var client = await services
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest(name));
        return client.Id;
    }
}
