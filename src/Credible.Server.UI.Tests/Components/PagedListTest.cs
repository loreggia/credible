using Credible.Server.UI.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Icons = Microsoft.FluentUI.AspNetCore.Components.Icons;

namespace Credible.Server.UI.Tests.Components;

public class PagedListTest : UiTest
{
    private readonly PaginationState _pagination = new() { ItemsPerPage = 10 };

    [Test]
    public async Task BeforeTheGridHasLoaded_ShowsTheGrid()
    {
        var component = RenderList();

        await Assert.That(component.Find("#grid").ParentElement!.HasAttribute("hidden")).IsFalse();
        await Assert.That(component.FindAll("#empty")).IsEmpty();
        await Assert.That(component.FindComponents<FluentPaginator>()).IsEmpty();
    }

    [Test]
    public async Task WithoutRows_HidesTheGrid_AndShowsTheEmptyState()
    {
        var component = RenderList();

        await _pagination.SetTotalItemCountAsync(0, false);

        await component.WaitForElementAsync("#empty");
        // still rendered, so it can be refreshed
        await Assert.That(component.Find("#grid").ParentElement!.HasAttribute("hidden")).IsTrue();
        await Assert.That(component.FindComponents<FluentPaginator>()).IsEmpty();
    }

    [Test]
    public async Task WithOnePage_HidesThePaginator()
    {
        var component = RenderList();

        await _pagination.SetTotalItemCountAsync(10, false);

        await Assert.That(component.Find("#grid").ParentElement!.HasAttribute("hidden")).IsFalse();
        await Assert.That(component.FindAll("#empty")).IsEmpty();
        await Assert.That(component.FindComponents<FluentPaginator>()).IsEmpty();
    }

    [Test]
    public async Task WithMoreThanOnePage_ShowsThePaginator()
    {
        var component = RenderList();

        await _pagination.SetTotalItemCountAsync(11, false);

        await component.WaitForStateAsync(() => component.FindComponents<FluentPaginator>().Count == 1);
    }

    [Test]
    public async Task EmptyState_ShowsTheIconTitleDescriptionAndAction()
    {
        var component = Render<EmptyState>(p =>
            p.Add(x => x.Icon, new Icons.Regular.Size24.Key())
                .Add(x => x.Title, "No secrets yet")
                .Add(x => x.Description, "Add one.")
                .AddChildContent("<button id='create'>Create secret</button>")
        );

        var state = component.Find("[data-testid='empty-state']");
        await Assert.That(state.QuerySelector("h2")!.TextContent).IsEqualTo("No secrets yet");
        await Assert.That(state.TextContent).Contains("Add one.");
        await Assert.That(state.QuerySelector("#create")).IsNotNull();
        await Assert.That(state.QuerySelector("svg")).IsNotNull();
    }

    private IRenderedComponent<PagedList> RenderList() =>
        Render<PagedList>(p =>
            p.Add(x => x.Pagination, _pagination)
                .AddChildContent("<table id='grid'></table>")
                .Add(x => x.Empty, "<p id='empty'>Nothing here</p>")
        );
}
