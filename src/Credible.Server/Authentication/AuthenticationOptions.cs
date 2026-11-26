namespace Credible.Server.Authentication;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    public AuthenticationOptions()
    {
        AzureAd = new AzureAdOptions();
    }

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

        [Required]
        public string ApplicationId { get; set; } = null!;

        [Required]
        public string Instance { get; set; }

        public bool IsEnabled { get; set; }

        [Required]
        public string TenantId { get; set; } = null!;
    }
}
