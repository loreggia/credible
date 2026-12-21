using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class FolderTreeViewTest : UiTest
{
    private static readonly Guid ParentUid = Guid.NewGuid();
    private static readonly Guid ChildUid = Guid.NewGuid();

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
        // the edit button is shown on hover or selection, by its class
        await Assert.That(writableItem.QuerySelectorAll(":scope > .edit-button[slot='aside']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task ParentWithoutAccess_IsShownDimmed_AboveTheAccessibleFolder()
    {
        var component = Render<FolderTreeView>();
        await component.WaitForElementAsync("[data-folder='Child']");

        var parent = component.Find("[data-folder='Parent']");
        var parentItem = parent.Closest("fluent-tree-item")!;
        await Assert.That(parent.ClassList).Contains("no-access");
        await Assert.That(component.Find("[data-folder='Child']").ClassList).DoesNotContain("no-access");
        // the child is in its place in the tree, and the parent can't be edited or moved
        await Assert.That(parentItem.QuerySelector("[data-folder='Child']")).IsNotNull();
        await Assert.That(parentItem.QuerySelectorAll(":scope > [slot='aside']")).IsEmpty();
    }

    [Test]
    public async Task ReportsTheFolders_WithTheirParentsAndAccess()
    {
        IReadOnlyList<Folder>? folders = null;
        var component = Render<FolderTreeView>(p => p.Add(x => x.FoldersChanged, value => folders = value));
        await component.WaitForStateAsync(() => folders != null);

        var child = folders!.Single(f => f.Uid == ChildUid);
        await Assert.That(folders).Count().IsEqualTo(4);
        await Assert.That(child.Parent?.Uid).IsEqualTo(ParentUid);
        await Assert.That(child.Parent!.IsAccessible).IsFalse();
        await Assert.That(child.IsAccessible).IsTrue();
    }

    [Test]
    public async Task SelectingAFolder_ReportsItsUid()
    {
        Guid? selected = null;
        var component = Render<FolderTreeView>(p => p.Add(x => x.SelectedFolderIdChanged, uid => selected = uid));
        await component.WaitForElementAsync("[data-folder='Child']");

        await component.Find("[data-folder='Parent']").ClickAsync(new MouseEventArgs());
        await Assert.That(selected).IsEqualTo(ParentUid);

        await component.Find("[data-folder='Child']").ClickAsync(new MouseEventArgs());
        await Assert.That(selected).IsEqualTo(ChildUid);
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
                                new FolderListItem(ChildUid, "Child", ParentUid, null, 0, PermissionLevel.Read),
                                new FolderListItem(ParentUid, "Parent", null, null, 2, PermissionLevel.None),
                            ]
                        )
                    ),
                }
            );
    }
}
