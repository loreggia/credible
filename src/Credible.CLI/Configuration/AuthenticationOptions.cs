namespace Credible.CLI.Configuration;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    [Required]
    public string ClientId { get; set; } = null!;

    [Required]
    public string ClientSecret { get; set; } = null!;
}
