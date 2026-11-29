using Credible.Server.UI.Pages.Search;
using Credible.Server.UI.Pages.Search.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Search;

public class SearchPageTest : UiTest
{
    private readonly SearchHandler _handler = new();

    public SearchPageTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    private NavigationManager Navigation => Context.Services.GetRequiredService<NavigationManager>();

    private IRenderedComponent<SearchPage> RenderWith(string? q)
    {
        Navigation.NavigateTo(q == null ? "/search" : $"/search?q={Uri.EscapeDataString(q)}");
        return Render<SearchPage>();
    }

    private static IRenderedComponent<FluentSelect<SearchFilterOption, string>> Select(
        IRenderedComponent<SearchPage> component,
        string label
    ) => component.FindComponents<FluentSelect<SearchFilterOption, string>>().Single(s => s.Instance.Label == label);

    private static IRenderedComponent<FluentTextInput> Input(IRenderedComponent<SearchPage> component, string label) =>
        component.FindComponents<FluentTextInput>().Single(i => (i.Instance.Label ?? i.Instance.AriaLabel) == label);

    private static string? Query(IRenderedComponent<SearchPage> component) => Input(component, "Query").Instance.Value;

    [Test]
    public async Task QueryFromTheUrl_IsSearched_AndShownInTheControls()
    {
        var component = RenderWith("db is:expired env:production in:Apps type:secret updated:<7d");
        await component.WaitForElementAsync("[data-group]");

        await Assert
            .That(_handler.Queries.Last())
            .IsEqualTo("db is:expired env:production in:Apps type:secret updated:<7d");
        await Assert.That(_handler.Takes.Last()).IsEqualTo("50");
        await Assert.That(Select(component, "Status").Instance.Value).IsEqualTo("expired");
        await Assert.That(Select(component, "Environment").Instance.Value).IsEqualTo("production");
        await Assert.That(Select(component, "Type").Instance.Value).IsEqualTo("secret");
        await Assert.That(Select(component, "Changed").Instance.Value).IsEqualTo("<7d");
        await Assert.That(Input(component, "Folder").Instance.Value).IsEqualTo("Apps");
    }

    [Test]
    public async Task Results_AreGroupedWithTheirCounts()
    {
        var component = RenderWith("db");
        await component.WaitForElementAsync("[data-group]");

        await Assert.That(component.FindAll("[data-group]")).Count().IsEqualTo(2);
        await Assert.That(component.Find("[data-group='Secret'] h2").TextContent.Trim()).IsEqualTo("Secrets (3)");
        await Assert
            .That(component.FindAll("[data-result]").Select(r => r.GetAttribute("data-result") ?? ""))
            .IsEquivalentTo(["Apps/Db", "Apps/Password", "Apps/Cert"]);
        await Assert.That(component.Markup).Contains("1 more;");
    }

    [Test]
    public async Task Control_SetsItsOperatorInTheQuery_AndTheUrl()
    {
        var component = RenderWith("db -is:revoked");
        await component.WaitForElementAsync("[data-group]");

        var status = Select(component, "Status");
        await component.InvokeAsync(() => status.Instance.ValueChanged.InvokeAsync("expiring"));

        await Assert.That(Query(component)).IsEqualTo("db -is:revoked is:expiring");
        await Assert.That(Navigation.Uri).IsEqualTo("http://localhost/search?q=db%20-is%3Arevoked%20is%3Aexpiring");
        await Assert.That(_handler.Queries.Last()).IsEqualTo("db -is:revoked is:expiring");

        // Any removes it again
        await component.InvokeAsync(() => Select(component, "Status").Instance.ValueChanged.InvokeAsync(""));
        await Assert.That(Query(component)).IsEqualTo("db -is:revoked");
    }

    [Test]
    public async Task FolderControl_QuotesPathsWithSpaces()
    {
        var component = RenderWith("db");
        await component.WaitForElementAsync("[data-group]");

        await component.InvokeAsync(() =>
            Input(component, "Folder").Instance.ValueChanged.InvokeAsync("Shared configs")
        );

        await Assert.That(Query(component)).IsEqualTo("db in:\"Shared configs\"");
    }

    [Test]
    public async Task TypedOperator_ShowsInItsControl()
    {
        var component = RenderWith(null);

        await component.InvokeAsync(() => Input(component, "Query").Instance.ValueChanged.InvokeAsync("db is:revoked"));
        await component.WaitForElementAsync("[data-group]");

        await Assert.That(Select(component, "Status").Instance.Value).IsEqualTo("revoked");
        await Assert.That(Navigation.Uri).IsEqualTo("http://localhost/search?q=db%20is%3Arevoked");
    }

    [Test]
    public async Task InvalidQuery_ShowsWhy_WithoutARequest()
    {
        var component = RenderWith(null);

        await component.InvokeAsync(() => Input(component, "Query").Instance.ValueChanged.InvokeAsync("is:pending"));

        await Assert
            .That(component.Find("[data-testid='query-error']").TextContent)
            .StartsWith("Unknown value 'pending'");
        await Assert.That(_handler.Queries).IsEmpty();
    }

    [Test]
    public async Task EmptyQuery_ExplainsTheOperators()
    {
        var component = RenderWith(null);

        await Assert.That(component.Markup).Contains("Secrets are never found by their value");
        await Assert.That(_handler.Queries).IsEmpty();
    }
}
