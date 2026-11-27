using Credible.Server.UI.Components;
using Credible.Server.UI.Utilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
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

        var component = Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Bell"));
        component.Render(p => p.Add(c => c.SelectedIcon, "Cake"));

        await Assert.That(ImportCount(Module)).IsEqualTo(1);
    }

    [Test]
    public async Task Expand_ScrollsToTheSelectedIcon()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var scroll = module.SetupVoid("scrollBy", _ => true);
        scroll.SetVoidResult();

        var component = Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Cake"));
        await ExpandAsync(component);

        // the icons are sorted by name: Alarm, Bell, Cake
        var invocation = scroll.Invocations.Single();
        await Assert.That(invocation.Arguments[1]).IsEqualTo(2 * 32);
        await Assert.That(component.Find($"[id='{invocation.Arguments[0]}']")).IsNotNull();
    }

    [Test]
    public async Task Expand_WithoutSelection_DoesNotScroll()
    {
        var module = Context.JSInterop.SetupModule(Module);

        var component = Render<IconSelection>();
        await ExpandAsync(component);

        await Assert.That(module.Invocations).IsEmpty();
    }

    [Test]
    public async Task ImportFails_ExpandStillWorks()
    {
        FailImport(Module, "not found");

        var component = Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Cake"));
        await ExpandAsync(component);

        await Assert.That(IconButtonNames(component)).IsEquivalentTo(["Alarm", "Bell", "Cake"]);
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task ScrollFails_ExpandStillWorks()
    {
        var module = Context.JSInterop.SetupModule(Module);
        module.SetupVoid("scrollBy", _ => true).SetException(new JSException("no element"));

        var component = Render<IconSelection>(p => p.Add(c => c.SelectedIcon, "Cake"));
        await ExpandAsync(component);

        await Assert.That(IconButtonNames(component)).IsEquivalentTo(["Alarm", "Bell", "Cake"]);
    }

    [Test]
    public async Task Search_FiltersTheIcons()
    {
        var component = Render<IconSelection>();
        await ExpandAsync(component);
        await Assert.That(IconButtonNames(component)).IsEquivalentTo(["Alarm", "Bell", "Cake"]);

        await component
            .FindComponent<FluentTextInput>()
            .InvokeAsync(() => component.FindComponent<FluentTextInput>().Instance.ValueChanged.InvokeAsync("ca"));

        await Assert.That(IconButtonNames(component)).IsEquivalentTo(["Cake"]);
    }

    [Test]
    public async Task Click_SelectsTheIcon()
    {
        string? selected = null;
        var component = Render<IconSelection>(p =>
            p.Add(c => c.SelectedIconChanged, (string? name) => selected = name)
        );
        await ExpandAsync(component);

        await component.Find("[data-icon='Bell']").ClickAsync(new());

        await Assert.That(selected).IsEqualTo("Bell");
    }

    private static Task ExpandAsync(IRenderedComponent<IconSelection> component)
    {
        var item = component.FindComponent<FluentAccordionItem>();
        return item.InvokeAsync(() => item.Instance.ExpandedChanged.InvokeAsync(true));
    }

    private static List<string> IconButtonNames(IRenderedComponent<IconSelection> component) =>
        component.FindAll("[data-icon]").Select(b => b.GetAttribute("data-icon")!).ToList();

    // icons as Fluent UI defines them: classes nested in a class per size
    private static class TestIcons
    {
        public sealed class Alarm()
            : Icon(nameof(Alarm), IconVariant.Regular, IconSize.Size20, "<path d=\"M1 1h1z\"/>");

        public sealed class Bell() : Icon(nameof(Bell), IconVariant.Regular, IconSize.Size20, "<path d=\"M2 2h1z\"/>");

        public sealed class Cake() : Icon(nameof(Cake), IconVariant.Regular, IconSize.Size20, "<path d=\"M3 3h1z\"/>");
    }
}
