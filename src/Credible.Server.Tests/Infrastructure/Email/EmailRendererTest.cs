using System.Globalization;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Infrastructure.Localization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Tests.Infrastructure.Email;

public class EmailRendererTest
{
    private static readonly EmailMessage Full = new("Subject", "The heading")
    {
        Paragraphs = ["First paragraph.", "Second paragraph."],
        Details = [new EmailDetail("Secret", "Apps/Db"), new EmailDetail("Environment", "staging")],
        Action = new EmailAction("Open it", "https://credible.example.com/secrets?folder=1&item=2"),
        Notes = ["A note."],
    };

    [Test]
    public async Task Html_ContainsTheContent()
    {
        var rendered = await RenderAsync(Full);

        await Assert.That(rendered.Subject).IsEqualTo("Subject");
        await Assert.That(rendered.Html).StartsWith("<!DOCTYPE html>");
        await Assert.That(rendered.Html).Contains("The heading");
        await Assert.That(rendered.Html).Contains("Second paragraph.");
        await Assert.That(rendered.Html).Contains("Apps/Db");
        await Assert.That(rendered.Html).Contains(">Open it</a>");
        await Assert.That(rendered.Html).Contains("href=\"https://credible.example.com/secrets?folder=1&amp;item=2\"");
        await Assert.That(rendered.Html).Contains("A note.");
        await Assert.That(rendered.Html).Contains(">credible.example.com</a>");
    }

    [Test]
    public async Task Html_EncodesTheValues()
    {
        var rendered = await RenderAsync(
            new EmailMessage("Subject", "<b>heading</b>")
            {
                Paragraphs = ["<script>alert(1)</script>"],
                Details = [new EmailDetail("Secret", "Apps/<img src=x>")],
            }
        );

        await Assert.That(rendered.Html).DoesNotContain("<script>");
        await Assert.That(rendered.Html).DoesNotContain("<img");
        await Assert.That(rendered.Html).DoesNotContain("<b>heading");
        await Assert.That(rendered.Html).Contains("&lt;script&gt;");
    }

    [Test]
    public async Task Html_LeavesOutTheMissingParts()
    {
        var rendered = await RenderAsync(new EmailMessage("Subject", "Heading") { Paragraphs = ["Text."] }, null);

        await Assert.That(rendered.Html).DoesNotContain("<a ");
        await Assert.That(rendered.Html).DoesNotContain("If the button doesn't work");
        await Assert.That(rendered.Html).Contains("Sent by Credible.");
    }

    [Test]
    public async Task Text_ContainsTheContent()
    {
        var rendered = await RenderAsync(Full);

        await Assert
            .That(rendered.Text.ReplaceLineEndings("\n"))
            .IsEqualTo(
                """
                The heading
                ===========

                First paragraph.

                Second paragraph.

                Secret: Apps/Db
                Environment: staging

                Open it:
                https://credible.example.com/secrets?folder=1&item=2

                --
                A note.

                Sent by Credible at https://credible.example.com/.
                """
            );
    }

    [Test]
    [Arguments(null, "en", "en")]
    [Arguments(null, "de", "de")]
    [Arguments("en", "de", "en")]
    [Arguments("de", "en", "de")]
    // no longer supported
    [Arguments("eo", "de", "de")]
    public async Task Language_IsTheRecipients_ElseTheDefaultOne(
        string? language,
        string defaultLanguage,
        string expected
    )
    {
        // whatever the language of the request is
        var culture = CultureInfo.GetCultureInfo("fr-CH");
        CultureInfo.CurrentUICulture = culture;

        var rendered = await RenderAsync(
            () => Full with { Heading = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName },
            language: language,
            defaultLanguage: defaultLanguage
        );

        await Assert.That(rendered.Html).Contains($"<html lang=\"{expected}\">");
        await Assert.That(rendered.Text).StartsWith(expected);
        await Assert
            .That(rendered.Text)
            .EndsWith(
                expected == "de"
                    ? "Gesendet von Credible unter https://credible.example.com/."
                    : "Sent by Credible at https://credible.example.com/."
            );
        await Assert.That(CultureInfo.CurrentUICulture).IsEqualTo(culture);
    }

    internal static async Task<RenderedEmail> RenderAsync(
        EmailMessage message,
        string? authority = "https://credible.example.com",
        string? language = null,
        string defaultLanguage = "en"
    ) => await RenderAsync(() => message, authority, language, defaultLanguage);

    internal static async Task<RenderedEmail> RenderAsync(
        Func<EmailMessage> createMessage,
        string? authority = "https://credible.example.com",
        string? language = null,
        string defaultLanguage = "en"
    )
    {
        // the component services of the server (through MVC), with scope validation as in development: the renderer
        // must not resolve scoped services from the root provider
        var builder = WebApplication.CreateBuilder();
        var collection = builder.Services;
        collection.AddControllersWithViews();
        collection.AddRazorPages();
        var services = collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await Assert
            .That(
                collection.Any(d =>
                    d.ServiceType.Name == "ComponentsActivitySource" && d.Lifetime == ServiceLifetime.Scoped
                )
            )
            .IsTrue();
        var renderer = new EmailRenderer(
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLoggerFactory.Instance,
            Options.Create(new AuthenticationOptions { Authority = authority! }),
            new TestOptions<LanguageOptions>(new LanguageOptions { DefaultLanguage = defaultLanguage })
        );
        return await renderer.RenderAsync(language, createMessage);
    }
}
