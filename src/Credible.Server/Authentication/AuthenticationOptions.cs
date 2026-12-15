namespace Credible.Server.Authentication;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    public AuthenticationOptions()
    {
        AzureAd = new AzureAdOptions();
    }

    /// <summary>
    /// Whether visitors can create a local account on the registration page. Off by default: administrators create
    /// the users, and the first administrator signs in with the admin bootstrap token.
    /// </summary>
    public bool AllowRegistration { get; set; }

    [Required]
    public string Authority { get; set; } = null!;

    public AzureAdOptions AzureAd { get; set; }

    /// <summary>
    /// The certificate for encrypting the issued tokens. Without one, a development certificate is generated and stored
    /// in the current user's certificate store.
    /// </summary>
    public CertificateOptions EncryptionCertificate { get; set; } = new();

    /// <summary>
    /// The issuers of CI id tokens that federated credentials may trust, by name. Configuration adds entries (e.g. a
    /// self-hosted GitLab) or overrides the defaults; an empty value disables one. A <c>*</c> stands for one path
    /// segment, e.g. Azure DevOps's organization ID. Azure DevOps service newer connections issue their
    /// tokens from the Entra ID tenant instead (<c>https://login.microsoftonline.com/{tenant}/v2.0</c>), which has to be
    /// added; the <c>vstoken.dev.azure.com</c> issuer is retired on 2027-07-01.
    /// </summary>
    public Dictionary<string, string> FederatedIssuers { get; set; } =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["GitHub"] = "https://token.actions.githubusercontent.com",
            ["GitLab"] = "https://gitlab.com",
            ["AzureDevOps"] = "https://vstoken.dev.azure.com/*",
            ["Bitbucket"] = "https://api.bitbucket.org/2.0/workspaces/*/pipelines-config/identity/oidc",
        };

    /// <summary>
    /// How long a CI id token may be valid at most, counted from when the server receives it, with 10 minutes' tolerance;
    /// tokens that expire later are refused. GitLab's tokens are valid for as long as the job may run, Azure Pipelines'
    /// tokens for 24 hours and 5 minutes.
    /// </summary>
    public TimeSpan FederatedTokenMaxLifetime { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// The certificate for signing the issued tokens. Without one, a development certificate is generated and stored in
    /// the current user's certificate store.
    /// </summary>
    public CertificateOptions SigningCertificate { get; set; } = new();

    [Required]
    public string[] UiRedirectUrls { get; set; } = [];

    public class AzureAdOptions
    {
        public AzureAdOptions()
        {
            Instance = "https://login.microsoftonline.com/";
        }

        /// <summary>
        /// Whether an Azure AD login without a matching account creates one. On by default. When off, only users that
        /// already exist (matched by email) can sign in with Azure AD.
        /// </summary>
        public bool AllowRegistration { get; set; } = true;

        [Required]
        public string ApplicationId { get; set; } = null!;

        [Required]
        public string Instance { get; set; }

        public bool IsEnabled { get; set; }

        [Required]
        public string TenantId { get; set; } = null!;
    }
}
