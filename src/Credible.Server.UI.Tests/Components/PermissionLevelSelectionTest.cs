using Credible.Server.UI.Components;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Tests.Components;

public class PermissionLevelSelectionTest : UiTest
{
    [Test]
    public async Task OffersReadWriteAndDenyByDefault()
    {
        var component = Render<PermissionLevelSelection>(p => p.Add(c => c.Name, "level"));

        await Assert.That(Options(component)).IsEquivalentTo(["Read", "Write", "Deny"]);
    }

    [Test]
    public async Task OffersOnlyTheGivenLevelsAndDeny()
    {
        var component = Render<PermissionLevelSelection>(p =>
            p.Add(c => c.Name, "level").Add(c => c.Levels, PermissionAreaLevels.Get(PermissionArea.Audit))
        );

        await Assert.That(Options(component)).IsEquivalentTo(["Read", "Deny"]);
    }

    private static List<string> Options(IRenderedComponent<PermissionLevelSelection> component) =>
        component.FindAll("fluent-radio").Select(e => e.GetAttribute("value")!).ToList();
}
