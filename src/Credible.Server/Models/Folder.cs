using Credible.Shared.Models.Permissions;

namespace Credible.Server.Models;

public class Folder
{
    public Folder(long id, Guid uid, string name, long? parentId)
    {
        Id = id;
        Uid = uid;
        Name = name;
        ParentId = parentId;
    }

    public List<Folder> Children { get; set; } = new();
    public long Id { get; set; }
    public string Name { get; set; }
    public Folder? Parent { get; set; }
    public long? ParentId { get; set; }
    public Guid? ParentUid { get; set; }
    public Dictionary<Guid, FolderPermission> Permissions { get; } = new();
    public Guid Uid { get; set; }

    public void AddPermission(FolderPermission permission)
    {
        if (!Permissions.TryGetValue(permission.Uid, out var existing))
        {
            Permissions.Add(permission.Uid, permission);
            return;
        }

        foreach (var userUid in permission.UserUids)
        {
            existing.UserUids.Add(userUid);
        }
    }

    public IReadOnlyCollection<long> GetIdPath()
    {
        var ids = new Stack<long>();
        ids.Push(Id);

        var parent = Parent;

        while (parent != null)
        {
            ids.Push(parent.Id);
            parent = parent.Parent;
        }

        return ids;
    }

    public PermissionLevel GetPermission(Guid userUid)
    {
        var level = PermissionLevel.Deny;

        var permissions = Permissions.Values.Where(p => p.UserUids.Contains(userUid));
        foreach (var permission in permissions)
        {
            level = GetHigherLevel(level, permission.Level);
        }

        if (Parent != null)
        {
            var parentLevel = Parent.GetPermission(userUid);
            level = GetHigherLevel(level, parentLevel);
        }

        return level;
    }

    public void SetParent(Folder parent)
    {
        Parent = parent;
        if (!parent.Children.Contains(this))
        {
            parent.Children.Add(this);
        }
    }

    private static PermissionLevel GetHigherLevel(PermissionLevel first, PermissionLevel second)
    {
        return (PermissionLevel)Math.Max((int)first, (int)second);
    }
}
