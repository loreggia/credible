using Credible.Server.Features.Folders;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Folders;

public class UpdatePermissionsTest : FeatureTest<UpdatePermissions.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task AddAndRemoveUserPermission()
    {
        var userUid1 = Guid.NewGuid();
        UseNormalUser(userUid1);
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));

        var userUid2 = Guid.NewGuid();
        var request = new UpdateFolderPermissionsRequest(
            folder.Uid,
            [new PermissionUpdateItem(null, userUid2, PermissionType.User, PermissionLevel.Read)]
        );
        await Handler.HandleAsync(request);

        UseNormalUser(userUid2);
        var folderListHandler = ServiceProvider.GetRequiredService<FolderList.Handler>();
        var getFolderResponse = await folderListHandler.HandleAsync(new FolderListRequest());
        Assert.NotNull(getFolderResponse);
        await Assert.That(getFolderResponse.Items).Contains(x => x.Uid == folder.Uid);

        UseNormalUser(userUid1);
        getFolderResponse = await folderListHandler.HandleAsync(new FolderListRequest());
        Assert.NotNull(getFolderResponse);
        await Assert.That(getFolderResponse.Items).DoesNotContain(x => x.Uid == folder.Uid);
    }

    [Test]
    public async Task RemovePermission()
    {
        UseAdminUser();
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var folder = await createFolderHandler.HandleAsync(new CreateFolderRequest("Folder", null, null));

        var userUid = Guid.NewGuid();
        var request = new UpdateFolderPermissionsRequest(
            folder.Uid,
            [new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Read)]
        );
        await Handler.HandleAsync(request);

        UseNormalUser(userUid);
        var folderListHandler = ServiceProvider.GetRequiredService<FolderList.Handler>();
        var getFolderResponse = await folderListHandler.HandleAsync(new FolderListRequest());
        Assert.NotNull(getFolderResponse);
        await Assert.That(getFolderResponse.Items).Contains(x => x.Uid == folder.Uid);

        UseAdminUser();
        request = new UpdateFolderPermissionsRequest(folder.Uid, []);
        await Handler.HandleAsync(request);

        UseNormalUser(userUid);
        getFolderResponse = await folderListHandler.HandleAsync(new FolderListRequest());
        Assert.NotNull(getFolderResponse);
        await Assert.That(getFolderResponse.Items).DoesNotContain(x => x.Uid == folder.Uid);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateFolderPermissionsRequest(Guid.Empty, null!))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateFolderPermissionsRequest(Guid.Empty, new List<PermissionUpdateItem>()))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateFolderPermissionsRequest(Guid.NewGuid(), null!))
        );
    }
}
