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
