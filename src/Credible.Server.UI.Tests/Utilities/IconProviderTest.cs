using Credible.Server.UI.Utilities;

namespace Credible.Server.UI.Tests.Utilities;

public class IconProviderTest
{
    private readonly IconProvider _provider = new();

    [Test]
    public async Task IconNames_ListsTheFluentIconsSorted()
    {
        await Assert.That(_provider.IconNames).Contains("Folder");
        await Assert.That(_provider.IconNames).IsOrderedBy(n => n, StringComparer.Ordinal);
    }

    [Test]
    public async Task GetIcon_ReturnsTheIconByName()
    {
        var icon = _provider.GetIcon("Folder");

        await Assert.That(icon).IsNotNull();
        await Assert.That(icon!.Name).IsEqualTo("Folder");
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("ReplayCircleFilled")] // a MudBlazor name stored by an older version
    public async Task GetIcon_ForNoOrAnUnknownName_ReturnsNull(string? name)
    {
        await Assert.That(_provider.GetIcon(name)).IsNull();
    }
}
