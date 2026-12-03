using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Fills in the <see cref="EmailOptions.FromAddress"/> if it isn't set: <c>credible@</c> and the host of the
/// <see cref="AuthenticationOptions.Authority"/>.
/// </summary>
public class EmailOptionsDefaults : IPostConfigureOptions<EmailOptions>
{
    private readonly IOptions<AuthenticationOptions> _authenticationOptions;

    public EmailOptionsDefaults(IOptions<AuthenticationOptions> authenticationOptions)
    {
        _authenticationOptions = authenticationOptions;
    }

    public void PostConfigure(string? name, EmailOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.FromAddress))
        {
            options.FromAddress = GetDefaultFromAddress(_authenticationOptions.Value.Authority);
        }
    }

    /// <summary>
    /// The default from address for an authority, e.g. <c>credible@credible.example.com</c> for
    /// <c>https://credible.example.com</c>, or null if the authority isn't an absolute URL.
    /// </summary>
    /// <param name="authority">The <see cref="AuthenticationOptions.Authority"/>.</param>
    public static string? GetDefaultFromAddress(string? authority) =>
        Uri.TryCreate(authority, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.IdnHost)
            ? $"credible@{uri.IdnHost}"
            : null;
}
