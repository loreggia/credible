using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using HomePage = Credible.Server.UI.Pages.Home.Home;

namespace Credible.Server.UI.Tests.Pages.Home;

public class HomeTest : UiTest
{
    private static readonly Guid FolderUid = Guid.Parse("7a1c0000-0000-4000-8000-000000000001");
    private static readonly Guid SecretUid = Guid.Parse("7a1c0000-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset Date = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly HomeHandler _handler = new();

    public HomeTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task NeedsAttention_ListsTheSoonest_LinkingToEach_WithShowAll()
    {
        var now = DateTimeOffset.UtcNow;
        _handler.Expiring =
        [
            Expiring("App/expired", now.AddDays(-2.5), isExpired: true, environment: "Production"),
            Expiring("App/cert", now.AddDays(5.5), kind: SecretKind.File),
            .. Enumerable.Range(1, 5).Select(i => Expiring($"App/s{i}", now.AddDays(10 + i))),
        ];

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("tr[data-expiring]").Count > 0);

        var rows = component.FindAll("tr[data-expiring]");
        await Assert.That(rows.Count).IsEqualTo(5);

        var expired = component.Find("tr[data-expiring='App/expired']");
        await Assert.That(expired.TextContent).Contains("Override for Production");
        var badge = expired.QuerySelector("fluent-badge")!;
        await Assert.That(badge.TextContent + badge.GetAttribute("content")).Contains("Expired 2 days ago");
        await Assert.That(badge.GetAttribute("title")).IsEqualTo(now.AddDays(-2.5).ToLocalTime().ToString("g"));

        var file = component.Find("tr[data-expiring='App/cert']");
        await Assert.That(file.TextContent).DoesNotContain("Override");
        await Assert
            .That(file.QuerySelector("fluent-link, a")!.GetAttribute("href"))
            .IsEqualTo($"/secrets?folder={FolderUid}&item={SecretUid}&type=File");

        var all = component.Find("[data-testid='needs-attention-all']");
        await Assert.That(all.TextContent).Contains("Show all 7");
        await Assert.That(all.GetAttribute("href")).IsEqualTo("/search?q=is:expiring");
    }

    [Test]
    public async Task NeedsAttention_AFew_NoShowAll()
    {
        _handler.Expiring = [Expiring("App/db", DateTimeOffset.UtcNow.AddDays(3))];

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("tr[data-expiring]").Count > 0);

        await Assert.That(component.FindAll("[data-testid='needs-attention-all']")).IsEmpty();
    }

    [Test]
    public async Task NeedsAttention_Nothing_SaysSo()
    {
        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("[data-testid='nothing-needs-attention']").Count > 0);

        await Assert
            .That(component.Find("[data-testid='needs-attention']").TextContent)
            .Contains("Nothing needs attention");
    }

    [Test]
    public async Task NeedsAttention_Fails_SaysSo_InsteadOfNothing()
    {
        _handler.FailExpiring = true;

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("couldn't be loaded"));

        await Assert.That(component.FindAll("[data-testid='nothing-needs-attention']")).IsEmpty();
    }

    [Test]
    public async Task GettingStarted_NewServer_FirstAndExpanded()
    {
        _handler.Setup = new HomeSetup(true, false);

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("[data-testid='getting-started']").Count > 0);

        var cards = component.FindAll(".fluent-card[data-testid]").Select(c => c.GetAttribute("data-testid")).ToList();
        await Assert.That(cards[0]).IsEqualTo("getting-started");
        await Assert.That(component.FindAll("fluent-accordion")).IsEmpty();
        await Assert.That(component.FindAll("[data-testid='cli-example']")).HasSingleItem();
        // no count tiles
        await Assert.That(component.FindAll("[data-tile]")).IsEmpty();
        await Assert.That(_handler.Paths).DoesNotContain(p => p.Contains("Summary"));
    }

    [Test]
    public async Task GettingStarted_SetUp_LastAndCollapsed()
    {
        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("[data-testid='getting-started']").Count > 0);

        var cards = component.FindAll(".fluent-card[data-testid]").Select(c => c.GetAttribute("data-testid")).ToList();
        await Assert.That(cards[0]).IsEqualTo("needs-attention");
        await Assert.That(cards[^1]).IsEqualTo("getting-started");
        var item = component.Find("[data-testid='getting-started'] fluent-accordion-item");
        await Assert.That(item.HasAttribute("expanded")).IsFalse();
        // the same style as the other cards' headings
        var heading = component.FindComponents<FluentText>().Single(t => t.Markup.Contains("Getting started")).Instance;
        await Assert.That(heading.Size).IsEqualTo(TextSize.Size500);
        await Assert.That(heading.Weight).IsEqualTo(TextWeight.Semibold);
    }

    [Test]
    public async Task WithoutAudit_NoRecentChanges()
    {
        UsePermissions((PermissionArea.Folders, PermissionLevel.Read));

        var component = Render<HomePage>();
        await component.WaitForStateAsync(() => component.FindAll("[data-testid='nothing-needs-attention']").Count > 0);

        await Assert.That(component.Markup).DoesNotContain("Recent changes");
        await Assert.That(_handler.Paths).DoesNotContain(p => p.Contains("RecentChanges"));
    }

    [Test]
    [Arguments(-0.5, "Expired today")]
    [Arguments(-1.5, "Expired 1 day ago")]
    [Arguments(-3.5, "Expired 3 days ago")]
    [Arguments(5.5, "Expires in 6 days")]
    public async Task RelativeExpiry_DescribesIt(double days, string expected)
    {
        var now = DateTimeOffset.UtcNow;
        var expiry = new SecretExpiry(now.AddDays(days), days < 0, days >= 0);

        await Assert.That(HomePage.RelativeExpiry(expiry, now)).IsEqualTo(expected);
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
    public async Task LinksInSentences_AreInline_LinksOnTheirOwnArent()
    {
        var component = Render<HomePage>();
        await component.WaitForElementAsync("tr[data-change]");

        var links = component.FindComponents<FluentLink>();
        await Assert
            .That(links.Where(l => l.Instance.Inline).Select(l => l.Instance.Href!))
            .IsEquivalentTo([
                "/secrets",
                "/clients",
                "https://credible.lloreggia.ch/cli/installation",
                "https://credible.lloreggia.ch/",
            ]);
        await Assert.That(links.Single(l => l.Instance.Href == "/audit").Instance.Inline).IsFalse();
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

    private static ExpiringSecretListItem Expiring(
        string path,
        DateTimeOffset expiresAt,
        bool isExpired = false,
        string? environment = null,
        SecretKind kind = SecretKind.Value
    ) => new(SecretUid, FolderUid, path, environment, new SecretExpiry(expiresAt, isExpired, !isExpired), kind);

    private sealed class HomeHandler : HttpMessageHandler
    {
        public IReadOnlyList<ExpiringSecretListItem> Expiring { get; set; } = [];

        public bool FailExpiring { get; set; }

        public HomeSetup Setup { get; set; } = new(true, true);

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
                "/api/v1/Home/Setup" => Setup,
                "/api/v1/Home/RecentChanges" => RecentChanges,
                "/api/v1/Secrets/Expiring" when FailExpiring => null,
                "/api/v1/Secrets/Expiring" => new ListResponse<ExpiringSecretListItem>(Expiring.Count, Expiring),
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
