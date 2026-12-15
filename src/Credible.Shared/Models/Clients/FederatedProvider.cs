namespace Credible.Shared.Models.Clients;

/// <summary>
/// The CI system a federated credential was set up for. It only selects the preset the UI shows; the server checks every
/// credential the same way.
/// </summary>
public enum FederatedProvider
{
    /// <summary>
    /// Any allowed issuer, with a subject and claim conditions entered by hand.
    /// </summary>
    Generic = 0,

    /// <summary>
    /// GitHub Actions (<c>https://token.actions.githubusercontent.com</c>).
    /// </summary>
    GitHub = 1,

    /// <summary>
    /// GitLab CI/CD, gitlab.com or a self-hosted instance.
    /// </summary>
    GitLab = 2,

    /// <summary>
    /// Azure Pipelines, through a service connection (its Entra ID tenant, or the older
    /// <c>https://vstoken.dev.azure.com/{organizationId}</c>).
    /// </summary>
    AzureDevOps = 3,

    /// <summary>
    /// Bitbucket Pipelines (<c>https://api.bitbucket.org/2.0/workspaces/{workspace}/pipelines-config/identity/oidc</c>).
    /// </summary>
    Bitbucket = 4,
}
