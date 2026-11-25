using Credible.Server.Models;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Models;

public class FolderTest
{
    [Test]
    public async Task EnsureProperties()
    {
        var uid = Guid.NewGuid();
        var folder = new Folder(1, uid, "name", 2, 0);

        Assert.NotNull(folder.Children);
        Assert.NotNull(folder.Permissions);
        await Assert.That(folder.Uid).IsEqualTo(uid);
        await Assert.That(folder.Id).IsEqualTo(1);
        await Assert.That(folder.ParentId).IsEqualTo(2);
        await Assert.That(folder.Name).IsEqualTo("name");
        Assert.Null(folder.Parent);
    }

    [Test]
    public async Task SetParent()
    {
        var parent = new Folder(1, Guid.NewGuid(), "parent", null, 0);
        var child = new Folder(2, Guid.NewGuid(), "child", null, 0);

        child.SetParent(parent);

        await Assert.That(parent.Children).HasSingleItem();
        await Assert.That(parent.Children.First()).IsEqualTo(child);
        await Assert.That(child.Parent).IsEqualTo(parent);
        await Assert.That(child.ParentId).IsEqualTo(1);

        child.SetParent(parent);
        await Assert.That(parent.Children).HasSingleItem();
        await Assert.That(parent.Children.First()).IsEqualTo(child);
        await Assert.That(child.Parent).IsEqualTo(parent);
        await Assert.That(child.ParentId).IsEqualTo(1);

        child.SetParent(null);
        await Assert.That(parent.Children).IsEmpty();
        Assert.Null(child.Parent);
        Assert.Null(child.ParentId);
    }

    [Test]
    public async Task UserGroupPermissions()
    {
        var parent = new Folder(1, Guid.NewGuid(), "parent", null, 0);
        var child = new Folder(2, Guid.NewGuid(), "child", null, 0);
        child.SetParent(parent);

        var userGroupUid = Guid.NewGuid();
        var user1Uid = Guid.NewGuid();
        var user2Uid = Guid.NewGuid();

        var permission1 = new FolderPermission(
            Guid.NewGuid(),
            PermissionLevel.Write,
            PermissionType.UserGroup,
            userGroupUid,
            "user-group",
            user1Uid,
            user2Uid
        );
        var permission2 = new FolderPermission(
            Guid.NewGuid(),
            PermissionLevel.Deny,
            PermissionType.UserGroup,
            userGroupUid,
            "user-group"
        );

        parent.AddPermission(permission1);
        parent.AddPermission(permission1);
        parent.AddPermission(permission2);

        var user1Permission = parent.GetPermission(user1Uid);
        var user2Permission = parent.GetPermission(user2Uid);

        await Assert.That(user1Permission).IsEqualTo(PermissionLevel.Write);
        await Assert.That(user2Permission).IsEqualTo(PermissionLevel.Write);
        await Assert.That(parent.Permissions.Count).IsEqualTo(2);
    }

    [Test]
    public async Task UserPermissions()
    {
        var parent = new Folder(1, Guid.NewGuid(), "parent", null, 0);
        var child1 = new Folder(2, Guid.NewGuid(), "child-1", null, 0);
        var child2 = new Folder(3, Guid.NewGuid(), "child-2", null, 0);

        child1.SetParent(parent);
        child2.SetParent(child1);

        var userUid = Guid.NewGuid();
        var readPermission = new FolderPermission(
            Guid.NewGuid(),
            PermissionLevel.Read,
            PermissionType.User,
            userUid,
            "test-user"
        );
        var writePermission = new FolderPermission(
            Guid.NewGuid(),
            PermissionLevel.Write,
            PermissionType.User,
            userUid,
            "test-user"
        );
        parent.AddPermission(readPermission);
        child1.AddPermission(writePermission);

        var parentPermission = parent.GetPermission(userUid);
        var child1Permission = child1.GetPermission(userUid);
        var child2Permission = child2.GetPermission(userUid);

        await Assert.That(parentPermission).IsEqualTo(PermissionLevel.Read);
        await Assert.That(child1Permission).IsEqualTo(PermissionLevel.Write);
        await Assert.That(child2Permission).IsEqualTo(PermissionLevel.Write);
    }
}
