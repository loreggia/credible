using Credible.Server.Features.Folders;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Folders;

public class FolderListTest : FeatureTest<FolderList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task EmptyList()
    {
        var request = new FolderListRequest();

        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.TotalCount).IsEqualTo(0);
        Assert.NotNull(response.Items);
        await Assert.That(response.Items).IsEmpty();
    }

    [Test]
    public async Task Filter()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 1", null, null));
        await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 2", null, null));
        var folder3 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Test", null, null));

        var request = new FolderListRequest { Filter = "test" };
        var response = await Handler.HandleAsync(request);

        await Assert.That(response.TotalCount).IsEqualTo(1);
        var folder = response.Items.First();
        await Assert.That(folder.Name).IsEqualTo("Test");
        await Assert.That(folder.Uid).IsEqualTo(folder3.Uid);
    }

    [Test]
    public async Task ListFolders()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder1", null, null));
        var folder2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder2", null, null));

        var request = new FolderListRequest();
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.TotalCount).IsEqualTo(2);
        Assert.NotNull(response.Items);
        await Assert.That(response.Items).Contains(x => x.Uid == folder1.Uid);
        await Assert.That(response.Items).Contains(x => x.Uid == folder2.Uid);
    }

    [Test]
    public async Task OnlyPermitted()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder1", null, null));

        UseNormalUser(Guid.NewGuid());
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);
        var folder2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder2", null, null));

        var request = new FolderListRequest();
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.TotalCount).IsEqualTo(1);
        Assert.NotNull(response.Items);
        await Assert.That(response.Items).DoesNotContain(x => x.Uid == folder1.Uid);
        await Assert.That(response.Items).Contains(x => x.Uid == folder2.Uid);
    }

    [Test]
    public async Task Paging()
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder1 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 1", null, null));
        var folder2 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 2", null, null));
        var folder3 = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder 3", null, null));

        var request = new FolderListRequest { PageIndex = 0, PageSize = 2 };
        var response = await Handler.HandleAsync(request);

        await Assert.That(response.TotalCount).IsEqualTo(3);
        await Assert.That(response.Items.Count).IsEqualTo(2);
        await Assert.That(response.Items).Contains(x => x.Uid == folder1.Uid);
        await Assert.That(response.Items).Contains(x => x.Uid == folder2.Uid);
        await Assert.That(response.Items).DoesNotContain(x => x.Uid == folder3.Uid);

        request = new FolderListRequest { PageIndex = 1, PageSize = 2 };
        response = await Handler.HandleAsync(request);

        await Assert.That(response.TotalCount).IsEqualTo(3);
        await Assert.That(response.Items).HasSingleItem();
        await Assert.That(response.Items).DoesNotContain(x => x.Uid == folder1.Uid);
        await Assert.That(response.Items).DoesNotContain(x => x.Uid == folder2.Uid);
        await Assert.That(response.Items).Contains(x => x.Uid == folder3.Uid);
    }
}
