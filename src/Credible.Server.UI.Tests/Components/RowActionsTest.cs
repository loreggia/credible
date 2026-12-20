using Credible.Server.UI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Components;

/// <summary>
/// A row's actions: Edit as an icon button, the other actions in a "More actions" menu.
/// </summary>
public class RowActionsTest : UiTest
{
    [Test]
    public async Task EditAndMenuItems_CallTheirHandlers()
    {
        var edited = 0;
        var deleted = 0;
        var component = Render<RowActions>(p =>
            p.Add(c => c.OnEdit, () => edited++).Add(c => c.ChildContent, Item("Delete", () => deleted++))
        );

        await FindByLabel(component, "Edit").ClickAsync(new());
        await ClickMenuItemAsync(FindMenuItems(component, "Delete").Single());

        await Assert.That(edited).IsEqualTo(1);
        await Assert.That(deleted).IsEqualTo(1);
        await Assert.That(component.FindAll("[aria-label='More actions']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task WithoutItems_ShowsNoMenuButton()
    {
        var component = Render<RowActions>(p => p.Add(c => c.OnEdit, () => { }));

        await Assert.That(component.FindAll("[aria-label='Edit']")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[aria-label='More actions']")).IsEmpty();
    }

    [Test]
    public async Task WithoutOnEdit_ShowsNoEditButton()
    {
        var component = Render<RowActions>(p => p.Add(c => c.ChildContent, Item("Delete", () => { })));

        await Assert.That(component.FindAll("[aria-label='Edit']")).IsEmpty();
        await Assert.That(FindMenuItems(component, "Delete")).Count().IsEqualTo(1);
    }

    private RenderFragment Item(string text, Action onClick) =>
        builder =>
        {
            builder.OpenComponent<FluentMenuItem>(0);
            builder.AddAttribute(
                1,
                nameof(FluentMenuItem.OnClick),
                EventCallback.Factory.Create<MenuItemEventArgs>(this, onClick)
            );
            builder.AddAttribute(2, nameof(FluentMenuItem.ChildContent), (RenderFragment)(b => b.AddContent(0, text)));
            builder.CloseComponent();
        };
}
