using System.Globalization;
using System.Text;
using Credible.Server.Infrastructure.Email.Templates;
using Credible.Server.Infrastructure.Localization;
using Credible.Server.Resources;
using Credible.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Infrastructure.Email;

/// <summary>
/// Renders an <see cref="EmailMessage"/> as HTML (<see cref="EmailLayout"/>) and as plain text. The footer links the
/// <see cref="AuthenticationOptions.Authority"/>, the address of the server.
/// </summary>
public class EmailRenderer
{
    private readonly IOptions<AuthenticationOptions> _authenticationOptions;
    private readonly IOptionsMonitor<LanguageOptions> _languageOptions;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IServiceScopeFactory _scopeFactory;

    public EmailRenderer(
        IServiceScopeFactory scopeFactory,
        ILoggerFactory loggerFactory,
        IOptions<AuthenticationOptions> authenticationOptions,
        IOptionsMonitor<LanguageOptions> languageOptions
    )
    {
        _scopeFactory = scopeFactory;
        _loggerFactory = loggerFactory;
        _authenticationOptions = authenticationOptions;
        _languageOptions = languageOptions;
    }

    /// <summary>
    /// Renders the mail.
    /// </summary>
    /// <param name="language">
    /// The recipient's language, or null for the <see cref="LanguageOptions.DefaultLanguage"/>.
    /// </param>
    /// <param name="createMessage">Creates the mail; it's called with the language set.</param>
    public async Task<RenderedEmail> RenderAsync(string? language, Func<EmailMessage> createMessage)
    {
        // applies until this method returns: the caller keeps its culture, as this method is async
        var culture = RequestCulture.GetDefaultCulture(
            Languages.Supported.Contains(language) ? language! : _languageOptions.CurrentValue.DefaultLanguage
        );
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        var message = createMessage();
        var site = GetSite(_authenticationOptions.Value.Authority);
        var parameters = ParameterView.FromDictionary(
            new Dictionary<string, object?>
            {
                [nameof(EmailLayout.Message)] = message,
                [nameof(EmailLayout.SiteUrl)] = site?.AbsoluteUri,
                [nameof(EmailLayout.SiteName)] = site?.Host,
            }
        );

        // in a scope of its own: the renderer needs scoped services (e.g. ComponentsActivitySource), and mails are
        // also sent outside of requests, e.g. by the expiry job
        await using var scope = _scopeFactory.CreateAsyncScope();
        await using var renderer = new HtmlRenderer(scope.ServiceProvider, _loggerFactory);
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<EmailLayout>(parameters)).ToHtmlString()
        );

        return new RenderedEmail(message.Subject, html, RenderText(message, site));
    }

    /// <summary>
    /// The plain text part: the same content as the HTML, with the button as its label and URL.
    /// </summary>
    /// <param name="message">The mail.</param>
    /// <param name="site">The address of the server, or null.</param>
    private static string RenderText(EmailMessage message, Uri? site)
    {
        var text = new StringBuilder();
        text.AppendLine(message.Heading);
        text.AppendLine(new string('=', message.Heading.Length));
        text.AppendLine();

        foreach (var paragraph in message.Paragraphs)
        {
            text.AppendLine(paragraph);
            text.AppendLine();
        }

        if (message.Details.Count > 0)
        {
            foreach (var detail in message.Details)
            {
                text.AppendLine($"{detail.Label}: {detail.Value}");
            }

            text.AppendLine();
        }

        if (message.Action is { } action)
        {
            text.AppendLine($"{action.Label}:");
            text.AppendLine(action.Url);
            text.AppendLine();
        }

        if (message.Notes.Count > 0)
        {
            text.AppendLine("--");
            foreach (var note in message.Notes)
            {
                text.AppendLine(note);
            }

            text.AppendLine();
        }

        text.Append(
            site == null
                ? EmailTexts.SentBy
                : string.Format(CultureInfo.CurrentCulture, EmailTexts.SentByAt, site.AbsoluteUri)
        );
        return text.ToString();
    }

    private static Uri? GetSite(string? authority) =>
        Uri.TryCreate(authority, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
}
