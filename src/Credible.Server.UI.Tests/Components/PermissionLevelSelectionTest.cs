using Credible.Server.UI.Components;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Tests.Components;

public class PermissionLevelSelectionTest : UiTest
{
    [Test]
    public async Task OffersReadWriteAndNoneByDefault()
    {
        var component = Render<PermissionLevelSelection>(p => p.Add(c => c.Name, "level"));

        await Assert.That(Options(component)).IsEquivalentTo(["Read", "Write", "None"]);
    }

    [Test]
    public async Task OffersOnlyTheGivenLevelsAndNone()
    {
        var component = Render<PermissionLevelSelection>(p =>
            p.Add(c => c.Name, "level").Add(c => c.Levels, PermissionAreaLevels.Get(PermissionArea.Audit))
        );

        await Assert.That(Options(component)).IsEquivalentTo(["Read", "None"]);
    }

    private static List<string> Options(IRenderedComponent<PermissionLevelSelection> component) =>
        component.FindAll("fluent-field[label-position='after'] label").Select(e => e.TextContent).ToList();
}
