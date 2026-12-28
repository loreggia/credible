using Credible.Server.UI.Extensions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Extensions;

/// <summary>
/// The texts of dialogs contain names, which may look like markup.
/// </summary>
public class DialogServiceExtensionsTest : UiTest
{
    [Test]
    [Arguments("a<b")]
    [Arguments("<b>ü</b> & <img src=x onerror=alert(1)>")]
    public async Task Confirm_ShowsMarkupAsText(string name)
    {
        _ = Providers;
        var dialogs = Context.Services.GetRequiredService<IDialogService>();

        // it completes when the dialog closes, or fails at once
        var confirmation = Providers.InvokeAsync(() => dialogs.ConfirmAsync("Delete", $"Delete '{name}'?", "Delete"));

        if (confirmation.IsFaulted)
        {
            await confirmation;
        }

        await Assert.That(Providers.Find("fluent-dialog-body").TextContent).Contains($"Delete '{name}'?");
    }

    [Test]
    [Arguments("a<b")]
    [Arguments("<b>ü</b> & <img src=x onerror=alert(1)>")]
    public async Task ShowPanel_ShowsMarkupInTheTitleAsText(string name)
    {
        _ = Providers;
        var dialogs = Context.Services.GetRequiredService<IDialogService>();

        var panel = Providers.InvokeAsync(() => dialogs.ShowPanelAsync<EmptyForm>($"Edit '{name}'", _ => { }));

        if (panel.IsFaulted)
        {
            await panel;
        }

        var body = await Providers.WaitForElementAsync("fluent-drawer-body");
        await Assert.That(body.TextContent).Contains($"Edit '{name}'");
    }

    private sealed class EmptyForm : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FluentDialogBody>(0);
            builder.CloseComponent();
        }
    }
}
