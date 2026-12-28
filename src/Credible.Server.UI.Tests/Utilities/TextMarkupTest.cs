using Credible.Server.UI.Utilities;

namespace Credible.Server.UI.Tests.Utilities;

public class TextMarkupTest
{
    [Test]
    public async Task Format_KeepsTheTextsMarkup_AndEncodesTheArguments()
    {
        var markup = TextMarkup.Format("Read <strong>{0}</strong>.", "<img src=x onerror=\"alert(1)\">");

        await Assert
            .That(markup.Value)
            .IsEqualTo("Read <strong>&lt;img src=x onerror=&quot;alert(1)&quot;&gt;</strong>.");
    }
}
