using System.Net;
using Bunit.TestDoubles;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using SecretsPage = Credible.Server.UI.Pages.Secrets.Secrets;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class SecretsPageTest : UiTest
{
    private static readonly Guid ParentUid = Guid.NewGuid();
    private static readonly Guid ChildUid = Guid.NewGuid();

    private BunitNavigationManager Navigation => Context.Services.GetRequiredService<BunitNavigationManager>();

    public SecretsPageTest()
    {
        Context.Services.AddSingleton<IconProvider>();
        Context.Services.AddSingleton(new HttpClient(new Api()) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task SelectingAFolder_ShowsItsPath_AndItsList()
    {
        var component = Render<SecretsPage>();
        await component.WaitForElementAsync("[data-folder='Child']");
        await Assert.That(component.FindAll("[data-testid='folder-breadcrumb']")).IsEmpty();

        await component.Find("[data-folder='Child']").ClickAsync(new MouseEventArgs());

        await component.WaitForElementAsync("[data-testid='folder-breadcrumb']");
        await Assert.That(component.Find("[data-testid='folder-name']").TextContent.Trim()).IsEqualTo("Child");
        await Assert.That(component.Find("[data-parent]").TextContent.Trim()).IsEqualTo("Parent");
        await Assert.That(component.Markup).Contains("Create secret");
    }

    [Test]
    public async Task SelectingAFolder_AddsItToTheUrl_AsANewHistoryEntry()
    {
        Navigation.NavigateTo($"/secrets?item={Guid.NewGuid()}&type=Value");
        var component = Render<SecretsPage>();
        await component.WaitForElementAsync("[data-folder='Child']");

        await component.Find("[data-folder='Child']").ClickAsync(new MouseEventArgs());

        await Assert.That(Navigation.Uri).IsEqualTo($"http://localhost/secrets?folder={ChildUid}");
        await Assert.That(Navigation.History.First().Options.ReplaceHistoryEntry).IsFalse();
    }

    [Test]
    public async Task TheFolderInTheUrl_IsSelected()
    {
        Navigation.NavigateTo($"/secrets?folder={ChildUid}");

        var component = Render<SecretsPage>();

        await component.WaitForElementAsync("[data-testid='folder-breadcrumb']");
        await Assert.That(component.Find("[data-testid='folder-name']").TextContent.Trim()).IsEqualTo("Child");
    }

    [Test]
    public async Task ClickingAParentWithoutAccess_InThePath_SelectsIt_AndSaysSo()
    {
        var component = Render<SecretsPage>();
        await component.WaitForElementAsync("[data-folder='Child']");
        await component.Find("[data-folder='Child']").ClickAsync(new MouseEventArgs());
        await component.WaitForElementAsync("[data-parent='Parent']");

        await component.Find("[data-parent='Parent']").ClickAsync(new MouseEventArgs());

        await Assert.That(component.Find("[data-testid='folder-name']").TextContent.Trim()).IsEqualTo("Parent");
        await Assert
            .That(component.Find("[data-testid='empty-state']").TextContent)
            .Contains("No access to this folder");
        await Assert.That(component.Markup).DoesNotContain("Create secret");
    }

    private sealed class Api : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                request.RequestUri!.AbsolutePath switch
                {
                    "/api/v1/folders" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<FolderListItem>(
                                2,
                                [
                                    new FolderListItem(ChildUid, "Child", ParentUid, null, 0, PermissionLevel.Read),
                                    new FolderListItem(ParentUid, "Parent", null, null, 0, PermissionLevel.None),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseFolderListItem
                        ),
                    },
                    "/api/v1/Folders/Items" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<FolderItem>(0, []),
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
