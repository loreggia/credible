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

    [Required]
    public string[] UiRedirectUrls { get; set; } = Array.Empty<string>();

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
