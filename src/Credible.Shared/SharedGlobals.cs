namespace Credible.Shared;

public static class SharedGlobals
{
    public const string UiClientId = "Credible.UI";

    /// <summary>
    /// The public client of the CLI's <c>credible login</c>: authorization code with PKCE through a loopback redirect,
    /// or the device flow.
    /// </summary>
    public const string CliClientId = "credible-cli";

    /// <summary>
    /// The redirect URI of <see cref="CliClientId"/>. The CLI listens on a free port of its own, which the server
    /// accepts for loopback addresses (RFC 8252, section 7.3).
    /// </summary>
    public const string CliRedirectUri = "http://127.0.0.1/callback";

    public static class ClaimTypes
    {
        public const string IdentityType = "idt";
        public const string Uid = "uid";
    }

    public static class Roles
    {
        public const string Admin = "Admin";
    }

    public static class Scopes
    {
        public const string Admin = "admin";
        public const string Api = "api";
        public const string Roles = "roles";
    }
}
