using Credible.Server.UI.Components;
using Microsoft.JSInterop;
using MudBlazor;

namespace Credible.Server.UI.Tests.Components;

public class CopyToClipboardTest : UiTest
{
    private const string Module = "./js/components/CopyToClipboard.js";

    [Test]
    public async Task ImportsTheModuleOnce()
    {
        Context.JSInterop.SetupModule(Module);

        var component = Context.Render<CopyToClipboard>(p => p.Add(c => c.Text, "first"));
        component.Render(p => p.Add(c => c.Text, "second"));

        await Assert.That(ImportCount(Module)).IsEqualTo(1);
    }

    [Test]
    public async Task Copy_CallsCopyToClipboardWithTheText()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var copy = module.SetupVoid("copyToClipboard", "secret value");
        copy.SetVoidResult();

        var component = Context.Render<CopyToClipboard>(p => p.Add(c => c.Text, "secret value"));
        await FindIconButton(component, Icons.Material.Filled.ContentCopy).ClickAsync(new());

        await Assert.That(copy.Invocations).HasSingleItem();
        await Assert.That(SnackbarMessages).IsEmpty();
    }

    [Test]
    public async Task Copy_WithoutText_DoesNothing()
    {
        var module = Context.JSInterop.SetupModule(Module);

        var component = Context.Render<CopyToClipboard>(p => p.Add(c => c.Text, ""));
        await FindIconButton(component, Icons.Material.Filled.ContentCopy).ClickAsync(new());

        await Assert.That(module.Invocations).IsEmpty();
    }

    [Test]
    public async Task ImportFails_ShowsAnErrorAndCopyDoesNothing()
    {
        FailImport(Module, "not found");

        var component = Context.Render<CopyToClipboard>(p => p.Add(c => c.Text, "secret value"));
        await FindIconButton(component, Icons.Material.Filled.ContentCopy).ClickAsync(new());

        await Assert.That(SnackbarMessages).HasSingleItem();
        await Assert.That(SnackbarMessages.Single()).Contains("not found");
    }

    [Test]
    public async Task CopyFails_ShowsAnError()
    {
        var module = Context.JSInterop.SetupModule(Module);
        module.SetupVoid("copyToClipboard", _ => true).SetException(new JSException("denied"));

        var component = Context.Render<CopyToClipboard>(p => p.Add(c => c.Text, "secret value"));
        await FindIconButton(component, Icons.Material.Filled.ContentCopy).ClickAsync(new());

        await Assert.That(SnackbarMessages).IsEquivalentTo(["Could not copy to the clipboard."]);
    }
}
