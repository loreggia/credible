namespace Credible.Server.Authentication;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    [Required]
    public string Authority { get; set; } = null!;

    [Required]
    public string[] UiRedirectUrls { get; set; } = Array.Empty<string>();
}
