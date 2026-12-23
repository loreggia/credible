using Credible.Server.UI.Components;

namespace Credible.Server.UI.Tests.Components;

/// <summary>
/// A missing value in a list's cell is shown muted, as a dash or in words.
/// </summary>
public class EmptyValueTest : UiTest
{
    [Test]
    public async Task ByDefault_ShowsADash_AnnouncedAsNone()
    {
        var component = Render<EmptyValue>();

        var text = component.Find("[data-empty]");
        await Assert.That(text.TextContent).IsEqualTo("–");
        await Assert.That(text.GetAttribute("aria-label")).IsEqualTo("None");
        await Assert.That(text.GetAttribute("style")).Contains("--colorNeutralForeground3");
    }

    [Test]
    public async Task WithText_ShowsIt_WithoutALabel()
    {
        var component = Render<EmptyValue>(p => p.Add(c => c.Text, "No value"));

        var text = component.Find("[data-empty]");
        await Assert.That(text.TextContent).IsEqualTo("No value");
        await Assert.That(text.HasAttribute("aria-label")).IsFalse();
    }
}
