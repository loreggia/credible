using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Credible.Server.Jobs;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Shows every mail the server sends, with sample data, rendered as it would be sent: <c>/dev/emails</c> lists them,
/// <c>/dev/emails/{name}</c> shows the HTML part and <c>/dev/emails/{name}?format=text</c> the plain text part, each in
/// the language of the request or of <c>?lang=</c>. Only mapped in development, to see changes to the mails without
/// sending any.
/// </summary>
public static class EmailPreviews
{
    /// <summary>
    /// The path of the list of previews.
    /// </summary>
    public const string Path = "/dev/emails";

    /// <summary>
    /// The mails with sample data.
    /// </summary>
    /// <param name="baseUrl">The address of the server, for the sample links, e.g. <c>https://localhost:5000</c>.</param>
    /// <param name="now">The current time.</param>
    public static IReadOnlyList<EmailPreview> Create(string baseUrl, DateTimeOffset now)
    {
        const string email = "jane.doe@example.com";
        var lifetime = TimeSpan.FromDays(1);
        var code = "CfDJ8AbCdEfGhIjKlMnOpQrStUvWxYz0123456789";
        var resetUrl = $"{baseUrl}/Identity/Account/ResetPassword?code={code}";
        var secretUrl =
            $"{baseUrl}/secrets?folder=0f8fad5b-d9cb-469f-a165-70867728950e"
            + "&item=7c9e6679-7425-40de-944b-e07fc1f90ae7&type=Value";

        return
        [
            new("email-confirmation", "Confirm an email address, after signing up or an administrator changed it", () =>
                IdentityEmails.EmailConfirmation(
                    email,
                    $"{baseUrl}/Identity/Account/ConfirmEmail?userId=42&code={code}&returnUrl=%2F",
                    lifetime
                )
            ),
            new("email-change", "Confirm a new email address, changed by the user", () =>
                IdentityEmails.EmailChangeConfirmation(
                    email,
                    "jane@example.org",
                    $"{baseUrl}/Identity/Account/ConfirmEmailChange?userId=42&email=jane%40example.org&code={code}",
                    lifetime
                )
            ),
            new("password-reset", "Forgot password", () => IdentityEmails.PasswordReset(email, resetUrl, lifetime)),
            new("set-password-new", "Set a password, for an account an administrator created", () =>
                IdentityEmails.SetPassword(email, resetUrl, lifetime, isNewAccount: true)
            ),
            new("set-password-reset", "Set a password, after an administrator reset it", () =>
                IdentityEmails.SetPassword(email, resetUrl, lifetime, isNewAccount: false)
            ),
            new("secret-expiring", "A secret value expires soon, to the users with Write on its folder", () =>
                SecretExpiryEmail.Create(
                    "Apps/Payments/Db",
                    "staging",
                    new SecretExpiry(now.AddDays(3), false, true),
                    now,
                    blockExpired: false,
                    secretUrl,
                    toConfiguredRecipients: false
                )
            ),
            new("secret-expired", "A secret value has expired and is blocked, to the configured recipients", () =>
                SecretExpiryEmail.Create(
                    "Apps/Payments/Db",
                    null,
                    new SecretExpiry(now.AddDays(-1), true, false),
                    now,
                    blockExpired: true,
                    secretUrl,
                    toConfiguredRecipients: true
                )
            ),
        ];
    }

    /// <summary>
    /// Maps the previews below <see cref="Path"/>.
    /// </summary>
    /// <param name="endpoints">The endpoints.</param>
    public static IEndpointRouteBuilder MapEmailPreviews(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(Path).AllowAnonymous().ExcludeFromDescription();

        group.MapGet(
            "/",
            async (string? lang, HttpRequest request, TimeProvider timeProvider, EmailRenderer renderer) =>
            {
                var language = GetLanguage(lang);
                var subjects = new List<(EmailPreview Preview, string Subject)>();
                foreach (var preview in Create(GetBaseUrl(request), timeProvider.GetUtcNow()))
                {
                    var rendered = await renderer.RenderAsync(language, preview.CreateMessage);
                    subjects.Add((preview, rendered.Subject));
                }

                return Results.Content(RenderIndex(subjects, language), "text/html", Encoding.UTF8);
            }
        );

        group.MapGet(
            "/{name}",
            async (
                string name,
                string? format,
                string? lang,
                HttpRequest request,
                TimeProvider timeProvider,
                EmailRenderer renderer
            ) =>
            {
                var preview = Create(GetBaseUrl(request), timeProvider.GetUtcNow()).FirstOrDefault(p => p.Name == name);
                if (preview == null)
                {
                    return Results.NotFound();
                }

                var rendered = await renderer.RenderAsync(GetLanguage(lang), preview.CreateMessage);
                return format == "text"
                    ? Results.Text(rendered.Text, "text/plain", Encoding.UTF8)
                    : Results.Content(rendered.Html, "text/html", Encoding.UTF8);
            }
        );

        return endpoints;
    }

    private static string GetLanguage(string? lang) =>
        Languages.Supported.Contains(lang) ? lang! : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    private static string GetBaseUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}{request.PathBase}";

    private static string RenderIndex(IReadOnlyList<(EmailPreview Preview, string Subject)> previews, string language)
    {
        var html = new StringBuilder();
        html.Append(
            """
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8" />
            <title>Mail previews</title>
            <style>
            body { margin: 0; font-family: 'Segoe UI', -apple-system, sans-serif; color: #242424; display: flex; height: 100vh; }
            nav { width: 320px; flex: none; overflow: auto; border-right: 1px solid #e0e0e0; padding: 16px; box-sizing: border-box; }
            h1 { font-size: 18px; margin: 0 0 4px; }
            nav > p { font-size: 13px; color: #616161; margin: 0 0 16px; }
            ul { list-style: none; margin: 0; padding: 0; }
            li { padding: 8px 0; border-bottom: 1px solid #f0f0f0; }
            li strong { display: block; font-size: 14px; }
            li span { display: block; font-size: 12px; color: #616161; margin: 2px 0 4px; }
            a { color: #007075; font-size: 13px; margin-right: 12px; }
            a[aria-current] { color: #242424; font-weight: 600; text-decoration: none; }
            iframe { flex: 1; border: 0; height: 100%; }
            </style>
            </head>
            <body>
            <nav>
            <h1>Mail previews</h1>
            <p>The mails the server sends, with sample data. Development only.</p>
            <p>
            """
        );

        foreach (var other in Languages.All)
        {
            var current = other.Tag == language ? " aria-current=\"true\"" : "";
            html.Append($"<a href=\"{Path}?lang={other.Tag}\"{current}>{HtmlEncoder.Default.Encode(other.Name)}</a>");
        }

        html.Append("</p><ul>");

        foreach (var (preview, subject) in previews)
        {
            var name = HtmlEncoder.Default.Encode(preview.Name);
            html.Append(
                $"""
                <li><strong>{HtmlEncoder.Default.Encode(subject)}</strong>
                <span>{HtmlEncoder.Default.Encode(preview.Description)}</span>
                <a href="{Path}/{name}?lang={language}" target="preview">HTML</a><a href="{Path}/{name}?lang={language}&amp;format=text" target="preview">Text</a></li>
                """
            );
        }

        var first =
            previews.Count > 0
                ? $"{Path}/{HtmlEncoder.Default.Encode(previews[0].Preview.Name)}?lang={language}"
                : "about:blank";
        html.Append(
            $"""
            </ul>
            </nav>
            <iframe name="preview" src="{first}" title="Preview"></iframe>
            </body>
            </html>
            """
        );
        return html.ToString();
    }
}

/// <summary>
/// A mail with sample data, shown by <see cref="EmailPreviews"/>.
/// </summary>
/// <param name="Name">The name in the URL, e.g. <c>password-reset</c>.</param>
/// <param name="Description">When the mail is sent.</param>
/// <param name="CreateMessage">Creates the mail, in the current language.</param>
public sealed record EmailPreview(string Name, string Description, Func<EmailMessage> CreateMessage);
