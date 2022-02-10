namespace Credible.CLI.Configuration;

public class ServerOptions
{
    public const string Section = "Credible:Server";

    [Required]
    public string Url { get; set; } = null!;
}
