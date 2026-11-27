using Credible.Server.UI.Components;
using Credible.Server.UI.Utilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Tests.Components;

public class IconSelectionTest : UiTest
{
    private const string Module = "./js/components/IconSelection.js";

    public IconSelectionTest()
    {
        Context.Services.AddSingleton(new IconProvider(typeof(TestIcons)));
    }

    [Test]
    public async Task ImportsTheModuleOnce()
    {
        Context.JSInterop.SetupModule(Module);

        var component = Context.Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Bell"));
        component.Render(p => p.Add(c => c.SelectedIcon, "Cake"));

        await Assert.That(ImportCount(Module)).IsEqualTo(1);
    }

    [Test]
    public async Task Expand_ScrollsToTheSelectedIcon()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var scroll = module.SetupVoid("scrollBy", _ => true);
        scroll.SetVoidResult();

        var component = Context.Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Cake"));
        await component.Find(".mud-expand-panel-header").ClickAsync(new());

        // the icons are sorted by name: Alarm, Bell, Cake
        var invocation = scroll.Invocations.Single();
        await Assert.That(invocation.Arguments[1]).IsEqualTo(2 * 32);
        await Assert.That(component.Find($"[id='{invocation.Arguments[0]}']")).IsNotNull();
    }

    [Test]
    public async Task Expand_WithoutSelection_DoesNotScroll()
    {
        var module = Context.JSInterop.SetupModule(Module);

        var component = Context.Render<IconSelection>();
        await component.Find(".mud-expand-panel-header").ClickAsync(new());

        await Assert.That(module.Invocations).IsEmpty();
    }

    [Test]
    public async Task ImportFails_ExpandStillWorks()
    {
        FailImport(Module, "not found");

        var component = Context.Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Cake"));
        await component.Find(".mud-expand-panel-header").ClickAsync(new());

        await Assert.That(component.FindAll(".mud-panel-expanded")).HasSingleItem();
        await Assert.That(SnackbarMessages).IsEmpty();
    }

    [Test]
    public async Task ScrollFails_ExpandStillWorks()
    {
        var module = Context.JSInterop.SetupModule(Module);
        module.SetupVoid("scrollBy", _ => true).SetException(new JSException("no element"));

        var component = Context.Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Cake"));
        await component.Find(".mud-expand-panel-header").ClickAsync(new());

        await Assert.That(component.FindAll(".mud-panel-expanded")).HasSingleItem();
    }

    [Test]
    public async Task Search_FiltersTheIcons()
    {
        var component = Context.Render<IconSelection>();
        await component.Find(".mud-expand-panel-header").ClickAsync(new());
        await Assert.That(IconButtonTexts(component)).IsEquivalentTo(["Alarm", "Bell", "Cake"]);

        await component.Find("input").InputAsync(new() { Value = "ca" });

        await Assert.That(IconButtonTexts(component)).IsEquivalentTo(["Cake"]);
    }

    private static List<string> IconButtonTexts(IRenderedComponent<IconSelection> component) =>
        component.FindAll(".mud-expand-panel button.mud-width-full").Select(b => b.TextContent.Trim()).ToList();

    // icons as MudBlazor defines them: names with '_' instead of 'i', values with the SVG paths
    private static class TestIcons
    {
        public const string Alarm = "<path d=\"M1 1h1z\"/>";
        public const string Bell = "<path d=\"M2 2h1z\"/>";
        public const string Cake = "<path d=\"M3 3h1z\"/>";
    }
}
