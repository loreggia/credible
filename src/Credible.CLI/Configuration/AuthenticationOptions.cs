namespace Credible.CLI.Configuration;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    public string ClientId { get; set; } = "";

    public string ClientSecret { get; set; } = "";
}
