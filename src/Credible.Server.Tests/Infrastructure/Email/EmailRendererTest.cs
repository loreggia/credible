using Credible.Server.Infrastructure.Email;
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

                Sent by Credible at https://credible.example.com/
                """
            );
    }

    internal static async Task<RenderedEmail> RenderAsync(
        EmailMessage message,
        string? authority = "https://credible.example.com"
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
            Options.Create(new AuthenticationOptions { Authority = authority! })
        );
        return await renderer.RenderAsync(message);
    }
}
