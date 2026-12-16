using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class FolderTreeViewTest : UiTest
{
    public FolderTreeViewTest()
    {
        Context.Services.AddSingleton<IconProvider>();
        Context.Services.AddSingleton(
            new HttpClient(new FoldersHandler()) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task OnlyTheHandle_OfWritableFolders_IsDraggable()
    {
        var component = Render<FolderTreeView>();
        await component.WaitForElementAsync("[data-folder='Writable']");

        var writable = component.Find("[data-folder='Writable']");
        var writableItem = writable.Closest("fluent-tree-item")!;
        var readOnlyItem = component.Find("[data-folder='ReadOnly']").Closest("fluent-tree-item")!;

        // the row itself isn't draggable, so clicking its name selects the folder
        await Assert.That(writable.HasAttribute("draggable")).IsFalse();
        // the handle is before the edit button
        await Assert
            .That(writableItem.QuerySelectorAll("[slot='aside'] .drag-handle[draggable='true']"))
            .Count()
            .IsEqualTo(1);
        await Assert.That(readOnlyItem.QuerySelectorAll(".drag-handle")).Count().IsEqualTo(0);
    }

    private sealed class FoldersHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(
                        new ListResponse<FolderListItem>(
                            2,
                            [
                                new FolderListItem(Guid.NewGuid(), "Writable", null, null, 0, PermissionLevel.Write),
                                new FolderListItem(Guid.NewGuid(), "ReadOnly", null, null, 1, PermissionLevel.Read),
                            ]
                        )
                    ),
                }
            );
    }
}
