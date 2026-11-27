using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Folders;

public class PermissionListTest : FeatureTest<PermissionList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task FolderUserGroupPermission()
    {
        UseAdminUser();

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder = new FolderEntity { Name = "Test" };
        await dbContext.Folders.AddAsync(folder);

        var userGroup = new UserGroupEntity { Name = "user-group" };
        await dbContext.UserGroups.AddAsync(userGroup);

        var permission = new PermissionEntity
        {
            Folder = folder,
            ObjectUid = userGroup.Uid,
            Level = PermissionLevel.Read,
            Type = PermissionType.UserGroup,
        };
        await dbContext.Permissions.AddAsync(permission);

        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder.Uid);
        var response = await Handler.HandleAsync(request, CancellationToken.None);

        Assert.NotNull(response);
        await Assert.That(response.Items).HasSingleItem();
        await Assert
            .That(response.Items)
            .Contains(x =>
                x.Type == PermissionType.UserGroup
                && x.ObjectUid == userGroup.Uid
                && x.Name == "user-group"
                && x.Level == PermissionLevel.Read
            );
    }

    [Test]
    public async Task FolderUserPermission()
    {
        UseAdminUser();

        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder = new FolderEntity { Name = "Test" };
        await dbContext.Folders.AddAsync(folder);

        var user = new UserEntity { Email = "user@test" };
        await dbContext.Users.AddAsync(user);

        var permission = new PermissionEntity
        {
            Folder = folder,
            ObjectUid = user.Uid,
            Type = PermissionType.User,
            Level = PermissionLevel.Read,
        };
        await dbContext.Permissions.AddAsync(permission);

        await dbContext.SaveChangesAsync();

        var request = new FolderPermissionListRequest(folder.Uid);
        var response = await Handler.HandleAsync(request, CancellationToken.None);

        Assert.NotNull(response);
        await Assert
            .That(response.Items)
            .Contains(x =>
                x.Type == PermissionType.User
                && x.ObjectUid == user.Uid
                && x.Name == "user@test"
                && x.Level == PermissionLevel.Read
            );
    }

    [Test]
    public async Task InvalidFolderUid()
    {
        UseAdminUser();

        var request = new FolderPermissionListRequest(Guid.NewGuid());

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(request, CancellationToken.None))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }
}
