namespace Credible.CLI.Configuration;

public class AuthenticationOptions
{
    public const string Section = "Credible:Authentication";

    public string ClientId { get; set; } = "";

    /// <summary>
    /// The client's private key (ECDSA P-256 or RSA), as PEM or the path of a PEM file; the CLI signs a short-lived client
    /// assertion with it instead of sending a secret.
    /// </summary>
    public string ClientKey { get; set; } = "";
}
