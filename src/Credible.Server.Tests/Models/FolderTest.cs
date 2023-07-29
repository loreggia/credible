using Credible.Server.Models;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Models;

public class FolderTest
{
    [Fact]
    public void EnsureProperties()
    {
        var uid = Guid.NewGuid();
        var folder = new Folder(1, uid, "name", 2, 0);

        Assert.NotNull(folder.Children);
        Assert.NotNull(folder.Permissions);
        Assert.Equal(uid, folder.Uid);
        Assert.Equal(1, folder.Id);
        Assert.Equal(2, folder.ParentId);
        Assert.Equal("name", folder.Name);
        Assert.Null(folder.Parent);
    }

    [Fact]
    public void SetParent()
    {
        var parent = new Folder(1, Guid.NewGuid(), "parent", null, 0);
        var child = new Folder(2, Guid.NewGuid(), "child", null, 0);

        child.SetParent(parent);

        Assert.Single(parent.Children);
        Assert.Equal(child, parent.Children.First());
        Assert.Equal(parent, child.Parent);
        Assert.Equal(1, child.ParentId);

        child.SetParent(parent);
        Assert.Single(parent.Children);
        Assert.Equal(child, parent.Children.First());
        Assert.Equal(parent, child.Parent);
        Assert.Equal(1, child.ParentId);

        child.SetParent(null);
        Assert.Empty(parent.Children);
        Assert.Null(child.Parent);
        Assert.Null(child.ParentId);
    }

    [Fact]
    public void UserGroupPermissions()
    {
        var parent = new Folder(1, Guid.NewGuid(), "parent", null, 0);
        var child = new Folder(2, Guid.NewGuid(), "child", null, 0);
        child.SetParent(parent);

        var userGroupUid = Guid.NewGuid();
        var user1Uid = Guid.NewGuid();
        var user2Uid = Guid.NewGuid();

        var permission1 = new FolderPermission(Guid.NewGuid(), PermissionLevel.Write, PermissionType.UserGroup, userGroupUid, "user-group", user1Uid, user2Uid);
        var permission2 = new FolderPermission(Guid.NewGuid(), PermissionLevel.Deny, PermissionType.UserGroup, userGroupUid, "user-group");

        parent.AddPermission(permission1);
        parent.AddPermission(permission1);
        parent.AddPermission(permission2);

        var user1Permission = parent.GetPermission(user1Uid);
        var user2Permission = parent.GetPermission(user2Uid);

        Assert.Equal(PermissionLevel.Write, user1Permission);
        Assert.Equal(PermissionLevel.Write, user2Permission);
        Assert.Equal(2, parent.Permissions.Count);
    }

    [Fact]
    public void UserPermissions()
    {
        var parent = new Folder(1, Guid.NewGuid(), "parent", null, 0);
        var child1 = new Folder(2, Guid.NewGuid(), "child-1", null, 0);
        var child2 = new Folder(3, Guid.NewGuid(), "child-2", null, 0);

        child1.SetParent(parent);
        child2.SetParent(child1);

        var userUid = Guid.NewGuid();
        var readPermission = new FolderPermission(Guid.NewGuid(), PermissionLevel.Read, PermissionType.User, userUid, "test-user");
        var writePermission = new FolderPermission(Guid.NewGuid(), PermissionLevel.Write, PermissionType.User, userUid, "test-user");
        parent.AddPermission(readPermission);
        child1.AddPermission(writePermission);

        var parentPermission = parent.GetPermission(userUid);
        var child1Permission = child1.GetPermission(userUid);
        var child2Permission = child2.GetPermission(userUid);

        Assert.Equal(PermissionLevel.Read, parentPermission);
        Assert.Equal(PermissionLevel.Write, child1Permission);
        Assert.Equal(PermissionLevel.Write, child2Permission);
    }
}
