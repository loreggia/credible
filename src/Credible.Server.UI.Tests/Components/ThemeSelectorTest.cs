using System.Globalization;
using Credible.Server.UI.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using NSubstitute;

namespace Credible.Server.UI.Tests.Components;

public class ThemeSelectorTest : UiTest
{
    private readonly IThemeService _themeService = Substitute.For<IThemeService>();

    public ThemeSelectorTest()
    {
        Context.Services.AddSingleton(_themeService);
    }

    [Test]
    [Arguments("en-US", "theme-Light", ThemeMode.Light)]
    [Arguments("en-US", "theme-System", ThemeMode.System)]
    [Arguments("de-DE", "theme-Dark", ThemeMode.Dark)]
    public async Task ChoosingATheme_AppliesItInEveryLanguage(string culture, string id, ThemeMode mode)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        var component = Render<ThemeSelector>();

        await ChooseAsync(component, id);

        await _themeService.Received(1).SetThemeAsync(mode);
        await Assert
            .That(component.FindAll("fluent-menu-item").Where(i => i.HasAttribute("checked")).Select(i => i.Id!))
            .IsEquivalentTo([id]);
    }

    [Test]
    public async Task UnknownItem_IsIgnored()
    {
        var component = Render<ThemeSelector>();

        // not through an item, as those raise the event only for their own ID
        var menu = component.FindComponent<FluentMenu>().Instance;
        await component.InvokeAsync(() =>
            menu.OnCheckedChanged.InvokeAsync(new MenuItemEventArgs { Id = "unknown", Checked = true })
        );

        await _themeService.DidNotReceiveWithAnyArgs().SetThemeAsync(default(ThemeMode));
    }

    private static Task ChooseAsync(IRenderedComponent<ThemeSelector> component, string id) =>
        component
            .Find($"#{id}")
            .TriggerEventAsync("onmenuitemchange", new MenuItemEventArgs { Id = id, Checked = true });
}
