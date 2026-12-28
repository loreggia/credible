using Credible.Server.UI.Components;

namespace Credible.Server.UI.Tests.Components;

public class TextWithLinksTest : UiTest
{
    [Test]
    public async Task PutsTheLinksWhereTheTextHasThem()
    {
        var component = Render<TextWithLinks>(parameters =>
            parameters
                .Add(c => c.Text, "{1} or {0}, with <code>--help</code>")
                .Add(c => c.Links, [new TextLink("/a", "First"), new TextLink("https://b", "Second", IsExternal: true)])
        );

        await Assert
            .That(string.Join(' ', component.Nodes.Select(n => n.TextContent.Trim()).Where(t => t.Length > 0)))
            .IsEqualTo("Second or First , with --help");
        await Assert.That(component.Find("code").TextContent).IsEqualTo("--help");
    }
}
