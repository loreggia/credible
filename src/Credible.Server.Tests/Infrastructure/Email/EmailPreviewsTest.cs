using Credible.Server.Infrastructure.Email;

namespace Credible.Server.Tests.Infrastructure.Email;

public class EmailPreviewsTest
{
    private static readonly IReadOnlyList<EmailPreview> Previews = EmailPreviews.Create(
        "https://localhost:5000",
        DateTimeOffset.UtcNow
    );

    [Test]
    public async Task Previews_HaveUniqueUrlNames()
    {
        await Assert.That(Previews.Select(p => p.Name)).IsEquivalentTo(Previews.Select(p => p.Name).Distinct());
        await Assert.That(Previews.All(p => Uri.IsWellFormedUriString(p.Name, UriKind.Relative))).IsTrue();
    }

    [Test]
    public async Task Previews_CoverEveryKindOfMail()
    {
        await Assert
            .That(Previews.Select(p => p.Name))
            .IsEquivalentTo([
                "email-confirmation",
                "email-change",
                "password-reset",
                "set-password-new",
                "set-password-reset",
                "secret-expiring",
                "secret-expired",
            ]);
    }

    [Test]
    public async Task Previews_Render()
    {
        foreach (var preview in Previews)
        {
            var rendered = await EmailRendererTest.RenderAsync(preview.Message);

            await Assert.That(rendered.Html).Contains(preview.Message.Action!.Label);
            await Assert.That(rendered.Html).Contains("https://localhost:5000/");
        }
    }
}
