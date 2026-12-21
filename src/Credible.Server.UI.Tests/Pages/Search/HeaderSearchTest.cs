using Credible.Server.UI.Pages.Search.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Search;

public class HeaderSearchTest : UiTest
{
    private readonly SearchHandler _handler = new();

    public HeaderSearchTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    private NavigationManager Navigation => Context.Services.GetRequiredService<NavigationManager>();

    private static Task TypeAsync(IRenderedComponent<HeaderSearch> component, string text) =>
        component.InvokeAsync(() => component.FindComponent<FluentTextInput>().Instance.ValueChanged.InvokeAsync(text));

    private static Task KeyAsync(IRenderedComponent<HeaderSearch> component, string key) =>
        component.Find("[data-testid='header-search']").KeyDownAsync(new KeyboardEventArgs { Key = key });

    private static List<string> Options(IRenderedComponent<HeaderSearch> component) =>
        component.FindAll("[role='option']").Select(o => o.GetAttribute("data-option") ?? "").ToList();

    private static string? Active(IRenderedComponent<HeaderSearch> component) =>
        component.FindAll("[role='option'][aria-selected='true']").SingleOrDefault()?.GetAttribute("data-option");

    [Test]
    public async Task RegistersTheShortcut()
    {
        var module = Context.JSInterop.SetupModule(HeaderSearch.ModulePath);
        var register = module.SetupVoid("register", HeaderSearch.InputId);
        register.SetVoidResult();

        Render<HeaderSearch>();

        await Assert.That(register.Invocations).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Typing_ShowsTheResultsByType_AndAllOfThem()
    {
        var component = Render<HeaderSearch>();

        await TypeAsync(component, "db");
        component.WaitForElement("[data-option='Password']");

        await Assert.That(Options(component)).IsEquivalentTo(["Db", "Password", "Cert", "See all results (4)"]);
        await Assert.That(component.Markup).Contains("Folders").And.Contains("Secrets");
        await Assert.That(component.FindAll("[data-expiry]")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[data-revoked]")).Count().IsEqualTo(1);
        await Assert.That(_handler.Queries).IsEquivalentTo(["db"]);
        await Assert.That(_handler.Takes).IsEquivalentTo(["5"]);
    }

    [Test]
    public async Task ArrowKeys_MoveThroughTheList_AndEnterOpensTheResult()
    {
        var component = Render<HeaderSearch>();
        await TypeAsync(component, "db");
        component.WaitForElement("[data-option='Password']");

        await KeyAsync(component, "ArrowDown");
        await Assert.That(Active(component)).IsEqualTo("Db");
        await KeyAsync(component, "ArrowDown");
        await KeyAsync(component, "ArrowDown");
        await KeyAsync(component, "ArrowUp");
        await Assert.That(Active(component)).IsEqualTo("Password");
        var input = component.Find($"#{HeaderSearch.InputId}");
        await Assert
            .That(input.GetAttribute("aria-activedescendant"))
            .IsEqualTo(component.Find("[role='option'][aria-selected='true']").Id);

        await KeyAsync(component, "Enter");

        await Assert.That(Navigation.Uri).IsEqualTo("http://localhost/secrets?item=a");
        await Assert.That(component.FindAll("[role='listbox']")).IsEmpty();
    }

    [Test]
    public async Task ArrowDown_StopsAtTheLastEntry_SeeAll()
    {
        var component = Render<HeaderSearch>();
        await TypeAsync(component, "db is:expiring");
        component.WaitForElement("[data-option='Password']");

        for (var i = 0; i < 10; i++)
        {
            await KeyAsync(component, "ArrowDown");
        }

        await Assert.That(Active(component)).IsEqualTo("See all results (4)");
        await KeyAsync(component, "Enter");
        await Assert.That(Navigation.Uri).IsEqualTo("http://localhost/search?q=db%20is%3Aexpiring");
    }

    [Test]
    public async Task Enter_WithoutAnEntry_OpensTheSearchPage()
    {
        var component = Render<HeaderSearch>();
        await TypeAsync(component, "db");
        component.WaitForElement("[data-option='Password']");

        await KeyAsync(component, "Enter");

        await Assert.That(Navigation.Uri).IsEqualTo("http://localhost/search?q=db");
    }

    [Test]
    public async Task SearchButton_OpensTheBoxOverTheHeader_AndFocusesIt_UntilItLosesTheFocus()
    {
        var module = Context.JSInterop.SetupModule(HeaderSearch.ModulePath);
        var focus = module.SetupVoid("focus", HeaderSearch.InputId);
        focus.SetVoidResult();
        var component = Render<HeaderSearch>();
        var box = () => component.Find("[data-testid='header-search']");
        await Assert.That(box().ClassList).DoesNotContain("expanded");

        // the button is shown instead of the box on a phone
        await component.Find(".header-search-toggle [aria-label='Search']").ClickAsync(new());

        await Assert.That(box().ClassList).Contains("expanded");
        await Assert.That(focus.Invocations).Count().IsEqualTo(1);

        await box().FocusOutAsync(new FocusEventArgs());

        await Assert.That(box().ClassList).DoesNotContain("expanded");
    }

    [Test]
    public async Task Escape_ClosesTheList()
    {
        var component = Render<HeaderSearch>();
        await TypeAsync(component, "db");
        component.WaitForElement("[role='listbox']");

        await KeyAsync(component, "Escape");

        await Assert.That(component.FindAll("[role='listbox']")).IsEmpty();
    }

    [Test]
    public async Task Operators_AreSuggested_AndCompleteTheWord()
    {
        var component = Render<HeaderSearch>();

        // the operators come first, then the results of what's typed so far
        await TypeAsync(component, "db i");
        await Assert.That(Options(component).Take(2)).IsEquivalentTo(["in:", "is:"]);

        // the incomplete operator isn't an error while it's suggested
        await TypeAsync(component, "db is:ex");
        await Assert.That(Options(component)).IsEquivalentTo(["is:expiring", "is:expired"]);
        await Assert.That(component.FindAll("[data-testid='search-error']")).IsEmpty();

        await KeyAsync(component, "ArrowDown");
        await KeyAsync(component, "ArrowDown");
        await KeyAsync(component, "Enter");

        await Assert.That(component.FindComponent<FluentTextInput>().Instance.Value).IsEqualTo("db is:expired ");
        await Assert.That(_handler.Queries.Last()).IsEqualTo("db is:expired ");
    }

    [Test]
    public async Task Environments_AreSuggestedForEnv()
    {
        var component = Render<HeaderSearch>();

        await TypeAsync(component, "-env:p");

        await Assert.That(Options(component).First()).IsEqualTo("-env:production");
    }

    [Test]
    public async Task InvalidQuery_ShowsWhy_WithoutARequest()
    {
        var component = Render<HeaderSearch>();

        await TypeAsync(component, "color:red");

        await Assert
            .That(component.Find("[data-testid='search-error']").TextContent)
            .StartsWith("Unknown operator 'color:'");
        await Assert.That(_handler.Queries).IsEmpty();
    }

    [Test]
    public async Task RefusedQuery_ShowsTheServersReason()
    {
        var component = Render<HeaderSearch>();

        await TypeAsync(component, "broken");
        component.WaitForElement("[data-testid='search-error']");

        await Assert
            .That(component.Find("[data-testid='search-error']").TextContent)
            .IsEqualTo("The server refused it.");
    }
}
