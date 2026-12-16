namespace Credible.CLI.Configuration;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    /// <summary>
    /// The short form of <see cref="Federated"/>'s environment variable (<c>Credible__Authentication__Federated</c>).
    /// </summary>
    public const string FederatedVariable = "CREDIBLE_FEDERATED";

    /// <summary>
    /// The short form of <see cref="FederatedAudience"/>'s environment variable.
    /// </summary>
    public const string FederatedAudienceVariable = "CREDIBLE_FEDERATED_AUDIENCE";

    /// <summary>
    /// The default of <see cref="FederatedTokenVariable"/>.
    /// </summary>
    public const string DefaultFederatedTokenVariable = "CREDIBLE_ID_TOKEN";

    public string ClientId { get; set; } = "";

    /// <summary>
    /// The client's private key (ECDSA P-256 or RSA), as PEM or the path of a PEM file; the CLI signs a short-lived client
    /// assertion with it instead of sending a secret.
    /// </summary>
    public string ClientKey { get; set; } = "";

    /// <summary>
    /// The CI system whose OIDC id token authenticates the client instead of a key (workload identity federation):
    /// <c>github</c>, <c>gitlab</c>, <c>azure</c>, <c>bitbucket</c>, <c>teamcity</c>, or <c>auto</c> to detect it. Empty to not use one.
    /// </summary>
    public string Federated { get; set; } = "";

    /// <summary>
    /// The audience to request the id token for (GitHub Actions); by default the server's issuer. GitLab and Bitbucket set
    /// the audience in the pipeline's YAML and Azure DevOps sets its own.
    /// </summary>
    public string FederatedAudience { get; set; } = "";

    /// <summary>
    /// The variable with GitLab's id token (an <c>id_tokens</c> entry of the job).
    /// </summary>
    public string FederatedTokenVariable { get; set; } = DefaultFederatedTokenVariable;

    /// <summary>
    /// The ID of the Azure DevOps service connection to request the id token for.
    /// </summary>
    public string FederatedServiceConnection { get; set; } = "";
}
