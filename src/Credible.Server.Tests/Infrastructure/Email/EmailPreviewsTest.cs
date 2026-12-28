using Credible.Server.Infrastructure.Email;
using Credible.Shared;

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
    public async Task Previews_Render_InEveryLanguage()
    {
        foreach (var preview in Previews)
        {
            var subjects = new HashSet<string>();
            foreach (var language in Languages.Supported)
            {
                EmailMessage? message = null;
                var rendered = await EmailRendererTest.RenderAsync(
                    () => message = preview.CreateMessage(),
                    language: language
                );

                await Assert.That(rendered.Text).Contains(message!.Action!.Label);
                await Assert.That(rendered.Html).Contains("https://localhost:5000/");
                subjects.Add(rendered.Subject);
            }

            await Assert.That(subjects).Count().IsEqualTo(Languages.All.Count);
        }
    }
}
