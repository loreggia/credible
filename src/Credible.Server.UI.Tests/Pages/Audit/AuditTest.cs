using System.Collections.Concurrent;
using System.Net;
using System.Web;
using AngleSharp.Dom;
using Credible.Server.UI.Pages.Audit.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using AuditPage = Credible.Server.UI.Pages.Audit.Audit;

namespace Credible.Server.UI.Tests.Pages.Audit;

public class AuditTest : UiTest
{
    private const string DeletedUserId = "3f2b7c1e-0000-4000-8000-000000000001";
    private static readonly DateTimeOffset Date = new(2026, 3, 4, 5, 6, 7, 89, TimeSpan.Zero);
    private readonly AuditHandler _handler = new();

    public AuditTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    private async Task<IRenderedComponent<AuditPage>> RenderPageAsync()
    {
        UsePermissions((PermissionArea.Audit, PermissionLevel.Read));
        var component = Render<AuditPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("alice@example.com"));
        return component;
    }

    private static IRenderedComponent<FluentSelect<AuditFilterOption, string>> Select(
        IRenderedComponent<AuditPage> component,
        string label
    ) => component.FindComponents<FluentSelect<AuditFilterOption, string>>().Single(s => s.Instance.Label == label);

    private static IRenderedComponent<FluentDatePicker<DateOnly?>> DatePicker(
        IRenderedComponent<AuditPage> component,
        string label
    ) => component.FindComponents<FluentDatePicker<DateOnly?>>().Single(s => s.Instance.Label == label);

    private System.Collections.Specialized.NameValueCollection LastListQuery() =>
        HttpUtility.ParseQueryString(_handler.ListRequests.Last().Query);

    [Test]
    public async Task ShowsTheNameOfTheUser_OrItsIdIfItHasNone()
    {
        var component = await RenderPageAsync();

        // the ID is in the tooltip
        await Assert.That(component.Find("[title='user-1']").TextContent).IsEqualTo("alice@example.com");
        await Assert.That(component.Find($"[title='{DeletedUserId}']").TextContent).IsEqualTo(DeletedUserId);
        await Assert.That(component.Find("[title='Unknown']").TextContent).IsEqualTo("System");
    }

    [Test]
    public async Task ShowsTheDateInLocalTime_WithTheUtcTimeInTheTooltip()
    {
        var component = await RenderPageAsync();

        var date = component.FindAll("[title='2026-03-04 05:06:07.089 UTC']");
        await Assert.That(date.Count).IsEqualTo(3);
        await Assert.That(date[0].TextContent).IsEqualTo(Date.ToLocalTime().ToString("G"));
    }

    [Test]
    public async Task ShowsTheEntityAndItsName_WithTheTableInTheTooltip()
    {
        var component = await RenderPageAsync();

        await Assert
            .That(component.Find("[title='Setting · Credible:Email:Smtp:Host (Setting)']").TextContent)
            .IsEqualTo("Setting · Credible:Email:Smtp:Host");
        // an entry without a name shows the entity alone, or its table if it has none
        await Assert
            .That(component.Find("[title='Authorization (OpenIddictAuthorizations)']").TextContent)
            .IsEqualTo("Authorization");
        await Assert.That(component.Find("[title='Folder (Folder)']").TextContent).IsEqualTo("Folder");
    }

    [Test]
    public async Task OnlyEntriesWithDetails_CanBeExpanded()
    {
        var component = await RenderPageAsync();

        await component.InvokeAsync(() => FindButton(component, "Expand all").Click());

        // only the setting has fields
        var details = component.FindAll("[data-testid='audit-fields']");
        await Assert.That(details.Count).IsEqualTo(1);
        await Assert.That(details[0].TextContent).Contains("smtp.example.com");
    }

    [Test]
    public async Task SearchComesFirst_ThenTheFilters_ThenExpandAndCollapseAll()
    {
        var component = await RenderPageAsync();

        var search = component.Find("[aria-label='Search']");
        IElement[] inOrder =
        [
            search,
            component.Find("[data-testid='filter-from']"),
            component.Find("[data-testid='filter-entity']"),
            FindButton(component, "Expand all"),
            FindButton(component, "Collapse all"),
        ];
        foreach (var (first, second) in inOrder.Zip(inOrder.Skip(1)))
        {
            await Assert
                .That(first.CompareDocumentPosition(second).HasFlag(DocumentPositions.Following))
                .IsTrue()
                .Because($"{first.OuterHtml} comes before {second.OuterHtml}");
        }

        // like the filters, so that it lines up with them
        await Assert.That(search.Closest("fluent-field")!.QuerySelector("label")?.TextContent).IsEqualTo("Search");
    }

    [Test]
    public async Task Filters_ShowAny_WhenNotSet()
    {
        var component = await RenderPageAsync();

        foreach (var label in new[] { "Type", "User", "Entity" })
        {
            var select = Select(component, label);
            await Assert.That(select.Instance.Value).IsEqualTo("");
            await Assert.That(select.Instance.Placeholder).IsEqualTo("Any");
            await Assert
                .That(select.Find("fluent-option[value='']").HasAttribute("selected"))
                .IsTrue()
                .Because($"{label} shows Any");
        }
    }

    [Test]
    public async Task UserFilter_ListsTheUsersOfTheAuditLog()
    {
        var component = await RenderPageAsync();
        await component.WaitForStateAsync(() => Select(component, "User").Instance.Items!.Count() > 1);

        await Assert
            .That(Select(component, "User").Instance.Items!.Select(o => o.Text))
            .IsEquivalentTo(["Any", "System", "alice@example.com"]);
        await Assert.That(_handler.UsersRequestCount).IsEqualTo(1);
    }

    [Test]
    public async Task Filters_AreSentToTheServer_FromTheFirstPage()
    {
        var component = await RenderPageAsync();

        await component.InvokeAsync(() => Select(component, "Type").Instance.ValueChanged.InvokeAsync("Update"));
        await component.InvokeAsync(() => Select(component, "User").Instance.ValueChanged.InvokeAsync("user-1"));
        await component.InvokeAsync(() => Select(component, "Entity").Instance.ValueChanged.InvokeAsync("Client"));
        await component.InvokeAsync(() =>
            DatePicker(component, "From").Instance.ValueChanged.InvokeAsync(new DateOnly(2026, 3, 1))
        );
        await component.InvokeAsync(() =>
            DatePicker(component, "To").Instance.ValueChanged.InvokeAsync(new DateOnly(2026, 3, 4))
        );

        var query = LastListQuery();
        await Assert.That(query["Type"]).IsEqualTo("Update");
        await Assert.That(query["User"]).IsEqualTo("user-1");
        await Assert.That(query["Entity"]).IsEqualTo("Client");
        await Assert.That(query["PageIndex"]).IsEqualTo("0");
        // whole days in the local time zone, the To date included
        await Assert
            .That(DateTimeOffset.Parse(query["From"]!))
            .IsEqualTo(new DateTimeOffset(new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Local)));
        await Assert
            .That(DateTimeOffset.Parse(query["To"]!))
            .IsEqualTo(new DateTimeOffset(new DateTime(2026, 3, 5, 0, 0, 0, DateTimeKind.Local)));
    }

    [Test]
    public async Task ClearFilters_SendsNoFilters()
    {
        var component = await RenderPageAsync();
        await Assert.That(component.Markup).DoesNotContain("Clear filters");

        await component.InvokeAsync(() => Select(component, "Type").Instance.ValueChanged.InvokeAsync("Delete"));
        await FindButton(component, "Clear filters").ClickAsync(new());

        var query = LastListQuery();
        await Assert.That(query["Type"]).IsEmpty();
        await Assert.That(Select(component, "Type").Instance.Value).IsEqualTo("");
        await Assert.That(component.Markup).DoesNotContain("Clear filters");
    }

    [Test]
    public async Task ToBeforeFrom_ShowsAWarning_AndAsksNothing()
    {
        var component = await RenderPageAsync();
        await component.InvokeAsync(() =>
            DatePicker(component, "From").Instance.ValueChanged.InvokeAsync(new DateOnly(2026, 3, 5))
        );
        var count = _handler.ListRequests.Count;

        await component.InvokeAsync(() =>
            DatePicker(component, "To").Instance.ValueChanged.InvokeAsync(new DateOnly(2026, 3, 4))
        );

        await Assert.That(component.FindAll("[data-testid='date-range-error']")).Count().IsEqualTo(1);
        await Assert.That(_handler.ListRequests.Count).IsEqualTo(count);
    }

    private static IElement FindButton(IRenderedComponent<AuditPage> component, string text) =>
        component.FindAll("fluent-button").Single(b => b.TextContent.Trim() == text);

    private sealed class AuditHandler : HttpMessageHandler
    {
        private int _usersRequestCount;

        public ConcurrentQueue<Uri> ListRequests { get; } = new();

        public int UsersRequestCount => _usersRequestCount;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/Audit/Users", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _usersRequestCount);
                return Respond(new List<AuditUser> { new("Unknown", "System"), new("user-1", "alice@example.com") });
            }

            ListRequests.Enqueue(request.RequestUri);
            return Respond(
                new ListResponse<AuditListItem>(
                    3,
                    [
                        new AuditListItem(
                            Date,
                            "Create",
                            "user-1",
                            "OpenIddictAuthorizations",
                            null,
                            [],
                            "alice@example.com",
                            "Authorization"
                        ),
                        new AuditListItem(Date, "Delete", DeletedUserId, "Folder", null, []),
                        new AuditListItem(
                            Date,
                            "Update",
                            "Unknown",
                            "Setting",
                            "6",
                            [new AuditField("Value", "smtp.example.com", "localhost", Changed: true)],
                            "System",
                            "Setting",
                            "Credible:Email:Smtp:Host"
                        ),
                    ]
                )
            );
        }

        private static Task<HttpResponseMessage> Respond<T>(T content) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(content) });
    }
}
