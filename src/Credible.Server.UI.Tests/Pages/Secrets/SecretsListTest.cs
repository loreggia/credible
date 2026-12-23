using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class SecretsListTest : UiTest
{
    private readonly ListHandler _handler = new();

    public SecretsListTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task ShowsWhereEachValueComesFrom()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-source='override']");

        await Assert.That(component.FindAll("[data-source='override']")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[data-source='default']")).Count().IsEqualTo(2);
        await Assert.That(component.FindAll("[data-source='none']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task AnotherEnvironmentsExpiringValue_IsFlagged_WithItsEnvironment()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-other-expiry]");

        var flag = component.Find("[data-other-expiry]");
        await Assert.That(flag.GetAttribute("aria-label")).IsEqualTo("Production value expires in 4 days");
        await Assert.That(flag.GetAttribute("title")).IsEqualTo("Production value expires in 4 days");
        await Assert.That(component.FindAll("[data-other-expiry]")).HasSingleItem();
    }

    [Test]
    public async Task ASecretWithoutAValue_SaysSo_InMutedText_WithoutAVersion()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-source='none']");

        var none = component.Find("[data-source='none']");
        await Assert.That(none.TagName).IsNotEqualTo("FLUENT-BADGE");
        await Assert.That(none.TextContent.Trim()).IsEqualTo("No value");
        var row = none.Closest("tr")!;
        await Assert.That(row.QuerySelector("[data-version]")).IsNull();
        await Assert.That(row.QuerySelector("[aria-label='None']")!.TextContent).IsEqualTo("–");
    }

    [Test]
    public async Task EnvironmentPicker_HasAVisibleLabel()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));

        await Assert.That(component.FindAll("label").Select(l => l.TextContent.Trim())).Contains("Environment");
    }

    [Test]
    public async Task NotAccessible_ShowsAMessage_WithoutLoadingTheFolder()
    {
        var component = Render<SecretsList>(p =>
            p.Add(x => x.FolderUid, Guid.NewGuid()).Add(x => x.IsAccessible, false)
        );

        await Assert
            .That(component.Find("[data-testid='empty-state']").TextContent)
            .Contains("No access to this folder");
        await Assert.That(component.Markup).Contains("You don't have access to this folder's secrets and transforms.");
        await Assert.That(component.FindAll(".fluent-data-grid")).IsEmpty();
        // nothing can be created or filtered there
        await Assert.That(component.Markup).DoesNotContain("Create secret");
        await Assert.That(_handler.Paths).DoesNotContain(p => p.Contains("/Folders/"));
    }

    [Test]
    public async Task NoFolder_GuidesToTheTree_WithoutTheToolbar()
    {
        var component = Render<SecretsList>();

        await Assert.That(component.Find("[data-testid='empty-state']").TextContent).Contains("Select a folder");
        // the guidance can't be dismissed, and there's no disabled toolbar
        await Assert.That(component.FindAll("fluent-message-bar")).IsEmpty();
        await Assert.That(component.Markup).DoesNotContain("Create secret");
        await Assert.That(component.FindAll("[data-testid='expiring-only']")).IsEmpty();
        await Assert.That(_handler.Paths).DoesNotContain(p => p.Contains("/Folders/"));
    }

    [Test]
    public async Task EmptyFolder_ShowsTheEmptyState_WithACreateButton_InsteadOfTheTable()
    {
        _handler.Empty = true;

        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-testid='empty-state']");

        var state = component.Find("[data-testid='empty-state']");
        await Assert.That(state.TextContent).Contains("No secrets yet");
        await Assert.That(state.QuerySelector("fluent-button")!.TextContent).Contains("Create secret");
        await Assert.That(component.Find(".fluent-data-grid").Closest("[hidden]")).IsNotNull();
        await Assert.That(component.FindComponents<FluentPaginator>()).IsEmpty();
    }

    [Test]
    public async Task OnePage_HidesThePaginator()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-kind='transform']");

        await Assert.That(component.FindAll("[data-testid='empty-state']")).IsEmpty();
        await Assert.That(component.FindComponents<FluentPaginator>()).IsEmpty();
    }

    [Test]
    public async Task OpenItem_OpensItsEditor_Once()
    {
        var item = new FolderItem(Guid.NewGuid(), "", FolderItemType.File);

        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()).Add(x => x.OpenItem, item));
        // the editor loads the secret
        await component.WaitForStateAsync(() => _handler.Paths.Contains($"/api/v1/Secrets/{item.Uid}"));
        component.Render(p => p.Add(x => x.OpenItem, item));

        await Assert.That(_handler.Paths.Count(p => p == $"/api/v1/Secrets/{item.Uid}")).IsEqualTo(1);
    }

    [Test]
    public async Task EditingARow_ReportsItsItem_AndNullOnceClosed_WithoutOpeningItAgain()
    {
        var reported = new List<FolderItem?>();
        var component = Render<SecretsList>(p =>
            p.Add(x => x.FolderUid, Guid.NewGuid())
                .Add(x => x.OpenItemChanged, (FolderItem? item) => reported.Add(item))
        );
        await component.WaitForElementAsync("[data-kind='file']");

        var edit = component.Find("[data-kind='file']").Closest("tr")!.QuerySelector("[aria-label='Edit']")!;
        await edit.ClickAsync(new MouseEventArgs());
        // the editor closes itself, as this API has no secret to load
        await component.WaitForStateAsync(() => reported.Count == 2);
        var opened = reported[0]!;
        // the page passes the item back from its query, as a new object, until it has handled the null
        component.Render(p => p.Add(x => x.OpenItem, opened with { Name = "" }));

        await Assert.That(opened.Type).IsEqualTo(FolderItemType.File);
        await Assert.That(reported[1]).IsNull();
        await Assert.That(_handler.Paths.Count(p => p == $"/api/v1/Secrets/{opened.Uid}")).IsEqualTo(1);
    }

    [Test]
    public async Task OpenItem_ClosesItsEditor_WhenItIsNoLongerAskedFor()
    {
        _handler.HoldSecrets = true;
        var item = new FolderItem(Guid.NewGuid(), "", FolderItemType.Value);
        var reported = new List<FolderItem?>();
        var component = Render<SecretsList>(p =>
            p.Add(x => x.FolderUid, Guid.NewGuid())
                .Add(x => x.OpenItem, item)
                .Add(x => x.OpenItemChanged, (FolderItem? i) => reported.Add(i))
        );
        var drawer = await Providers.WaitForElementAsync("fluent-drawer");
        // raised by the drawer's script in a browser, which tells the list the editor's dialog instance
        await drawer.TriggerEventAsync(
            "ondialogtoggle",
            new DialogToggleEventArgs
            {
                Id = drawer.Id,
                Type = "toggle",
                OldState = "closed",
                NewState = "open",
            }
        );

        // e.g. the back button
        component.Render(p => p.Add(x => x.OpenItem, null));

        await Providers.WaitForStateAsync(() => !Providers.Markup.Contains("Edit secret"));
        await Assert.That(reported.Last()).IsNull();
    }

    [Test]
    public async Task FileSecrets_ShowTheirSize_AndCanBeDownloaded()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-kind='file']");

        await Assert.That(component.Find("[data-kind='file']").TextContent).IsEqualTo("File · 4.2 KB");
        await Assert.That(component.FindAll("[data-kind='value']")).Count().IsEqualTo(3);
        await Assert.That(FindMenuItems(component, "Download")).Count().IsEqualTo(1);
        await Assert.That(component.Markup).Contains("Upload file");
    }

    [Test]
    public async Task Transforms_AreListedWithTheSecrets_WithoutAValue()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-kind='transform']");

        await Assert.That(component.FindAll("[data-kind='transform']")).Count().IsEqualTo(1);
        // the four secrets have a value badge, the transform doesn't
        await Assert.That(component.FindAll("[data-source]")).Count().IsEqualTo(4);
        await Assert.That(component.Markup).Contains("Create transform");
    }

    [Test]
    public async Task RevokedValues_ShowABadge_AndCanBeUnrevoked_OthersRevoked()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-revoked]");

        await Assert.That(component.FindAll("[data-revoked]")).Count().IsEqualTo(1);
        await Assert.That(FindMenuItems(component, "Undo revocation")).Count().IsEqualTo(1);
        // A and D have a value; C has none, and E is a transform
        await Assert.That(FindMenuItems(component, "Revoke")).Count().IsEqualTo(2);
    }

    [Test]
    public async Task ExpiringAndExpiredValues_ShowABadge()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-expiring]");

        await Assert.That(component.Find("[data-expiring]").OuterHtml).Contains("Expires in 6 days");
        await Assert.That(component.FindAll("[data-expired]")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task ExpiringSoon_ListsOnlyTheExpiringValues()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        await component.WaitForElementAsync("[data-expiring]");

        await component.Find("[data-testid='expiring-only']").ChangeAsync(true);
        await component.WaitForStateAsync(() => _handler.Queries.Any(q => q.Contains("ExpiringOnly=True")));

        await Assert.That(_handler.Queries.First()).Contains("ExpiringOnly=False");
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        /// <summary>
        /// The path of each request.
        /// </summary>
        public List<string> Paths { get; } = [];

        public List<string> Queries { get; } = [];

        /// <summary>
        /// Whether the folder has no items.
        /// </summary>
        public bool Empty { get; set; }

        /// <summary>
        /// Whether a secret's request never completes, so its editor stays open (loading) instead of closing itself
        /// on the not found response.
        /// </summary>
        public bool HoldSecrets { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            if (HoldSecrets && request.RequestUri.AbsolutePath.StartsWith("/api/v1/Secrets/"))
            {
                return new TaskCompletionSource<HttpResponseMessage>().Task;
            }
            if (request.RequestUri!.AbsolutePath == "/api/v1/Folders/Items")
            {
                Queries.Add(request.RequestUri.Query);
            }

            return Task.FromResult(
                request.RequestUri!.AbsolutePath switch
                {
                    "/api/v1/Folders/Items" when Empty => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<FolderItem>(0, []),
                            GeneratedJsonContext.Default.ListResponseFolderItem
                        ),
                    },
                    "/api/v1/Folders/Items" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<FolderItem>(
                                5,
                                [
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "A",
                                        FolderItemType.Value,
                                        SecretValueSource.Override,
                                        Expiry: new SecretExpiry(DateTimeOffset.UtcNow.AddDays(5.5), false, true)
                                    ),
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "B",
                                        FolderItemType.Value,
                                        SecretValueSource.Default,
                                        IsRevoked: true
                                    ),
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "C",
                                        FolderItemType.Value,
                                        SecretValueSource.None,
                                        OtherExpiry: new EnvironmentExpiry(
                                            "Production",
                                            new SecretExpiry(DateTimeOffset.UtcNow.AddDays(3.5), false, true)
                                        )
                                    ),
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "D",
                                        FolderItemType.File,
                                        SecretValueSource.Default,
                                        new SecretFileInfo("cert.pfx", "application/x-pkcs12", 4300),
                                        Expiry: new SecretExpiry(DateTimeOffset.UtcNow.AddDays(-1), true, false)
                                    ),
                                    new FolderItem(Guid.NewGuid(), "E", FolderItemType.Transform),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseFolderItem
                        ),
                    },
                    "/api/v1/Environments" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<EnvironmentListItem>(0, []),
                            GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                        ),
                    },
                    _ => new HttpResponseMessage(HttpStatusCode.NotFound),
                }
            );
        }
    }
}
