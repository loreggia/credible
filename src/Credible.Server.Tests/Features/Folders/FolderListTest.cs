using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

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

    [Test]
    public async Task ParentsOfAccessibleFolder()
    {
        var (app, backend, db, other, sibling) = await CreateTreeAsync();
        var userUid = Guid.NewGuid();
        await GrantReadAsync(db.Uid, userUid);

        UseNormalUser(userUid);
        var response = await Handler.HandleAsync(new FolderListRequest());

        // the folder counts, its parents are added so its path is known, without access
        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items.Count).IsEqualTo(3);
        await Assert.That(response.Items).Contains(x => x.Uid == db.Uid && x.Permission == PermissionLevel.Read);
        await Assert
            .That(response.Items)
            .Contains(x => x.Uid == backend.Uid && x.ParentUid == app.Uid && x.Permission == PermissionLevel.None);
        await Assert
            .That(response.Items)
            .Contains(x => x.Uid == app.Uid && x.ParentUid == null && x.Permission == PermissionLevel.None);
        await Assert.That(response.Items).DoesNotContain(x => x.Uid == other.Uid || x.Uid == sibling.Uid);
    }

    [Test]
    public async Task ParentsWithFilter()
    {
        var (app, backend, db, _, _) = await CreateTreeAsync();
        var userUid = Guid.NewGuid();
        await GrantReadAsync(db.Uid, userUid);

        UseNormalUser(userUid);

        // a parent's name doesn't match the folders it leads to
        var response = await Handler.HandleAsync(new FolderListRequest { Filter = "app" });
        await Assert.That(response.TotalCount).IsEqualTo(0);
        await Assert.That(response.Items).IsEmpty();

        response = await Handler.HandleAsync(new FolderListRequest { Filter = "db" });
        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items.Select(x => x.Uid)).IsEquivalentTo([db.Uid, backend.Uid, app.Uid]);
    }

    [Test]
    public async Task ParentWithAccessKeepsItsPermission()
    {
        var (app, backend, db, _, _) = await CreateTreeAsync();
        var userUid = Guid.NewGuid();
        await GrantReadAsync(db.Uid, userUid);
        await GrantReadAsync(app.Uid, userUid);

        UseNormalUser(userUid);
        var response = await Handler.HandleAsync(new FolderListRequest { Filter = "db" });

        // App isn't a match, but it's readable, so it's listed with its permission
        await Assert.That(response.TotalCount).IsEqualTo(1);
        await Assert.That(response.Items).Contains(x => x.Uid == app.Uid && x.Permission == PermissionLevel.Read);
        await Assert.That(response.Items).Contains(x => x.Uid == backend.Uid && x.Permission == PermissionLevel.Read);
    }

    [Test]
    public async Task ParentContentsStayRefused()
    {
        var (app, _, db, _, _) = await CreateTreeAsync();
        var userUid = Guid.NewGuid();
        await GrantReadAsync(db.Uid, userUid);

        UseNormalUser(userUid);
        var secretList = ServiceProvider.GetRequiredService<SecretList.Handler>();
        var folderItems = ServiceProvider.GetRequiredService<FolderItemList.Handler>();

        await Assert
            .ThrowsAsync<ApiException>(() => secretList.HandleAsync(new SecretListRequest(app.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => folderItems.HandleAsync(new FolderItemListRequest(app.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(await secretList.HandleAsync(new SecretListRequest(db.Uid))).IsNotNull();
    }

    /// <summary>
    /// Creates <c>App/Backend/Db</c>, <c>App/Frontend</c> and <c>Other</c> as the admin.
    /// </summary>
    private async Task<(
        CreateFolderResponse App,
        CreateFolderResponse Backend,
        CreateFolderResponse Db,
        CreateFolderResponse Other,
        CreateFolderResponse Sibling
    )> CreateTreeAsync()
    {
        var create = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var app = await create.HandleAsync(new CreateFolderRequest("App", null, null));
        var backend = await create.HandleAsync(new CreateFolderRequest("Backend", app.Uid, null));
        var db = await create.HandleAsync(new CreateFolderRequest("Db", backend.Uid, null));
        var sibling = await create.HandleAsync(new CreateFolderRequest("Frontend", app.Uid, null));
        var other = await create.HandleAsync(new CreateFolderRequest("Other", null, null));
        return (app, backend, db, other, sibling);
    }

    private async Task GrantReadAsync(Guid folderUid, Guid userUid)
    {
        var permissions = ServiceProvider.GetRequiredService<UpdatePermissions.Handler>();
        await permissions.HandleAsync(
            new UpdateFolderPermissionsRequest(
                folderUid,
                [new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Read)]
            )
        );
    }
}
