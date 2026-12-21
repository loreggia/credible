using Credible.Server.UI.Components;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Tests.Components;

public class CopyToClipboardTest : UiTest
{
    private const string Module = "./js/components/CopyToClipboard.js";

    [Test]
    public async Task ImportsTheModuleOnce()
    {
        Context.JSInterop.SetupModule(Module);

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, "first"));
        component.Render(p => p.Add(c => c.Text, "second"));

        await Assert.That(ImportCount(Module)).IsEqualTo(1);
    }

    [Test]
    public async Task Copy_CallsCopyToClipboardWithTheText()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var copy = module.SetupVoid("copyToClipboard", "secret value");
        copy.SetVoidResult();

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, "secret value"));
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        await Assert.That(copy.Invocations).HasSingleItem();
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task Inline_ShowsTheTextWithoutAFieldAndCopiesIt()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var copy = module.SetupVoid("copyToClipboard", "some id");
        copy.SetVoidResult();

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, "some id").Add(c => c.Inline, true));
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        await Assert.That(component.FindAll("fluent-text-input")).IsEmpty();
        await Assert.That(component.Markup).Contains("some id");
        await Assert.That(copy.Invocations).HasSingleItem();
    }

    [Test]
    public async Task ButtonOnly_ShowsOnlyTheButtonAndCopiesTheText()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var copy = module.SetupVoid("copyToClipboard", "some command");
        copy.SetVoidResult();

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, "some command").Add(c => c.ButtonOnly, true));
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        await Assert.That(component.Markup).DoesNotContain("some command");
        await Assert.That(copy.Invocations).HasSingleItem();
    }

    [Test]
    public async Task Inline_WithDisplayText_ShowsIt_WithTheWholeTextAsTooltip_AndCopiesTheWholeText()
    {
        const string id = "0d6f6c2e-9c1a-4d55-8a9e-2f1d3c4b5a69";
        var module = Context.JSInterop.SetupModule(Module);
        var copy = module.SetupVoid("copyToClipboard", id);
        copy.SetVoidResult();

        var component = Render<CopyToClipboard>(p =>
            p.Add(c => c.Text, id).Add(c => c.DisplayText, "0d6f6c2e…").Add(c => c.Inline, true)
        );
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        var text = component.Find($"[title='{id}']");
        await Assert.That(text.TextContent).IsEqualTo("0d6f6c2e…");
        await Assert.That(copy.Invocations).HasSingleItem();
    }

    [Test]
    public async Task Copy_WithoutText_DoesNothing()
    {
        var module = Context.JSInterop.SetupModule(Module);

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, ""));
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        await Assert.That(module.Invocations).IsEmpty();
    }

    [Test]
    public async Task ImportFails_ShowsAnErrorAndCopyDoesNothing()
    {
        FailImport(Module, "not found");

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, "secret value"));
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        await Assert.That(ToastMessages).HasSingleItem();
        await Assert.That(ToastMessages.Single()).Contains("not found");
    }

    [Test]
    public async Task CopyFails_ShowsAnError()
    {
        var module = Context.JSInterop.SetupModule(Module);
        module.SetupVoid("copyToClipboard", _ => true).SetException(new JSException("denied"));

        var component = Render<CopyToClipboard>(p => p.Add(c => c.Text, "secret value"));
        await FindByLabel(component, "Copy to clipboard").ClickAsync(new());

        await Assert.That(ToastMessages).IsEquivalentTo(["Could not copy to the clipboard."]);
    }
}
