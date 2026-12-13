using System.Data.Common;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// The SMTP server and credentials of the <c>Smtp</c> connection string:
/// <c>Endpoint=smtp://host:port;Username=...;Password=...</c>.
/// </summary>
/// <remarks>
/// The <c>Endpoint</c> is the form .NET Aspire passes in. The credentials can also be the endpoint's user info
/// (<c>smtp://user:password@host:port</c>), percent-encoded; the <c>Username</c> and <c>Password</c> keys win over it
/// and need no encoding, only double quotes around a value with a <c>;</c>.
/// </remarks>
/// <param name="Host">The host of the SMTP server.</param>
/// <param name="Port">The port of the SMTP server, 25 if the endpoint has none.</param>
/// <param name="UserName">The user name, or <c>null</c> to send without authentication.</param>
/// <param name="Password">The password.</param>
public sealed record SmtpConnection(string Host, int Port, string? UserName, string? Password)
{
    private const int DefaultPort = 25;

    /// <summary>
    /// Reads a connection string.
    /// </summary>
    /// <param name="connectionString">The <c>Smtp</c> connection string.</param>
    /// <returns>The SMTP server and credentials.</returns>
    /// <exception cref="InvalidOperationException">
    /// The connection string has no valid <c>Endpoint</c>. The message never contains the connection string, which can
    /// hold the password.
    /// </exception>
    public static SmtpConnection Parse(string? connectionString)
    {
        var builder = new DbConnectionStringBuilder();
        try
        {
            builder.ConnectionString = connectionString;
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                "The Smtp connection string is invalid; quote a value that contains a ';' with double quotes."
            );
        }

        if (
            !builder.TryGetValue("Endpoint", out var endpoint)
            || !Uri.TryCreate(endpoint?.ToString(), UriKind.Absolute, out var endpointUri)
            || string.IsNullOrEmpty(endpointUri.Host)
        )
        {
            throw new InvalidOperationException(
                "The Smtp connection string needs an Endpoint=smtp://host:port; give the credentials as "
                    + "Username=...;Password=... (or percent-encode them in the endpoint)."
            );
        }

        string? userName = null;
        string? password = null;
        if (!string.IsNullOrEmpty(endpointUri.UserInfo))
        {
            // the user info is still percent-encoded, and only the first ':' separates the two
            var separator = endpointUri.UserInfo.IndexOf(':');
            userName = Uri.UnescapeDataString(separator < 0 ? endpointUri.UserInfo : endpointUri.UserInfo[..separator]);
            password = separator < 0 ? null : Uri.UnescapeDataString(endpointUri.UserInfo[(separator + 1)..]);
        }

        if (builder.TryGetValue("Username", out var userNameValue))
        {
            userName = userNameValue?.ToString();
        }

        if (builder.TryGetValue("Password", out var passwordValue))
        {
            password = passwordValue?.ToString();
        }

        var port = endpointUri.IsDefaultPort || endpointUri.Port < 0 ? DefaultPort : endpointUri.Port;
        return new SmtpConnection(endpointUri.Host, port, string.IsNullOrEmpty(userName) ? null : userName, password);
    }

    /// <inheritdoc />
    public override string ToString() => $"{Host}:{Port}";
}
