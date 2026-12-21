using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;
using HomePage = Credible.Server.UI.Pages.Home.Home;

namespace Credible.Server.UI.Tests.Pages.Home;

public class HomeTest : UiTest
{
    private static readonly Guid FolderUid = Guid.Parse("7a1c0000-0000-4000-8000-000000000001");
    private static readonly Guid SecretUid = Guid.Parse("7a1c0000-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset Date = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    /// <summary>
    /// The secrets count as the tile shows it, in the culture the tests run in.
    /// </summary>
    private static readonly string Secrets = 1234.ToString("N0");

    private readonly HomeHandler _handler = new();

    public HomeTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task Tiles_SecretsFirst_EachALinkToItsPage()
    {
        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.Markup.Contains(Secrets));

        var tiles = component.FindAll("a[data-tile]");
        await Assert
            .That(tiles.Select(t => t.GetAttribute("data-tile")!))
            .IsEquivalentTo(
                ["Secrets", "Environments", "Clients", "Folders", "Transforms", "Users", "User Groups"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(tiles.Select(t => t.GetAttribute("href")!))
            .IsEquivalentTo(
                ["/secrets", "/environments", "/clients", "/secrets", "/secrets", "/users", "/usergroups"],
                CollectionOrdering.Matching
            );
        await Assert.That(component.Find("a[data-tile='Secrets']").TextContent).Contains(Secrets);
        await Assert.That(component.Find("a[data-tile='Environments']").TextContent).Contains("3");
        await Assert.That(_handler.Paths.Count(p => p == "/api/v1/Home/Summary")).IsEqualTo(1);
    }

    [Test]
    public async Task Tiles_LeaveOutTheAreasTheUserMayNotRead()
    {
        UsePermissions((PermissionArea.Folders, PermissionLevel.Read));

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.Markup.Contains(Secrets));

        await Assert
            .That(component.FindAll("a[data-tile]").Select(t => t.GetAttribute("data-tile")!))
            .IsEquivalentTo(["Secrets", "Environments", "Folders", "Transforms"], CollectionOrdering.Matching);
        // no recent changes without the audit
        await Assert.That(_handler.Paths).DoesNotContain(p => p.Contains("RecentChanges"));
    }

    [Test]
    public async Task Tiles_SummaryFails_ShowNoCount()
    {
        _handler.FailSummary = true;

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("fluent-skeleton").Count == 0);

        await Assert.That(component.Find("a[data-tile='Secrets']").TextContent).Contains("–");
    }

    [Test]
    public async Task RecentChanges_NameWhatChanged_AndLinkToIt()
    {
        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("App/db"));

        var secret = component.Find("tr[data-change='App/db']");
        await Assert.That(secret.TextContent).Contains("Updated secret");
        await Assert.That(secret.TextContent).Contains("alice@example.com");
        await Assert
            .That(secret.QuerySelector("fluent-link, a")!.GetAttribute("href"))
            .IsEqualTo($"/secrets?folder={FolderUid}&item={SecretUid}&type=File");

        var client = component.Find("tr[data-change='Pipeline']");
        await Assert.That(client.TextContent).Contains("Created client");
        await Assert
            .That(client.QuerySelector("fluent-link, a")!.GetAttribute("href"))
            .IsEqualTo("/clients?search=Pipeline");

        // what was deleted can't be opened
        var deleted = component.Find("tr[data-change='App/old']");
        await Assert.That(deleted.TextContent).Contains("Deleted secret");
        await Assert.That(deleted.QuerySelector("fluent-link, a")).IsNull();

        var permission = component.Find("tr[data-change='App']");
        await Assert.That(permission.TextContent).Contains("Updated permission on folder");
        await Assert
            .That(permission.QuerySelector("fluent-link, a")!.GetAttribute("href"))
            .IsEqualTo($"/secrets?folder={FolderUid}");
    }

    [Test]
    public async Task CliExample_InACodeBlock_WithItsCopyButton()
    {
        var component = Render<HomePage>();

        var block = component.Find("[data-testid='cli-example']");
        await Assert
            .That(block.QuerySelector("pre")!.TextContent)
            .Contains("export Credible__Server__Url=http://localhost");
        await Assert.That(block.QuerySelector("[aria-label='Copy to clipboard']")).IsNotNull();
        // no text area, which wrapped the lines
        await Assert.That(component.FindAll("fluent-textarea")).IsEmpty();
    }

    private sealed class HomeHandler : HttpMessageHandler
    {
        public bool FailSummary { get; set; }

        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri!.AbsolutePath;
            lock (Paths)
            {
                Paths.Add(path);
            }

            object? content = path switch
            {
                "/api/v1/Home/Summary" when FailSummary => null,
                "/api/v1/Home/Summary" => new HomeSummary(1234, 5, 2, 3, 4, 6, 1),
                "/api/v1/Home/RecentChanges" => RecentChanges,
                "/api/v1/Secrets/Expiring" => new ListResponse<ExpiringSecretListItem>(0, []),
                _ => null,
            };

            return Task.FromResult(
                content == null
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(content) }
            );
        }

        private static IReadOnlyList<RecentChange> RecentChanges =>
            [
                new(
                    Date,
                    "Update",
                    RecentChangeKind.Secret,
                    "Secret",
                    "App/db",
                    true,
                    FolderUid,
                    SecretUid,
                    SecretKind.File,
                    "user-1",
                    "alice@example.com"
                ),
                new(
                    Date,
                    "Create",
                    RecentChangeKind.Client,
                    "OpenIddictApplications",
                    "Pipeline",
                    true,
                    null,
                    null,
                    null,
                    "user-1",
                    "alice@example.com"
                ),
                new(
                    Date,
                    "Delete",
                    RecentChangeKind.Secret,
                    "Secret",
                    "App/old",
                    false,
                    null,
                    null,
                    null,
                    "user-1",
                    null
                ),
                new(
                    Date,
                    "Update",
                    RecentChangeKind.Permission,
                    "Permission",
                    "App",
                    true,
                    FolderUid,
                    null,
                    null,
                    "user-1",
                    null
                ),
            ];
    }
}
