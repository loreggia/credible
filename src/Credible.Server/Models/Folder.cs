using System.Diagnostics.CodeAnalysis;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Models;

public class Folder
{
    private readonly HashSet<Folder> _children = [];
    private readonly Dictionary<Guid, FolderPermission> _permissions = new();

    public Folder(long id, Guid uid, string name, long? parentId, int sortOrder)
    {
        Id = id;
        Uid = uid;
        Name = name;
        ParentId = parentId;
        SortOrder = sortOrder;
    }

    public IReadOnlyCollection<Folder> Children => _children;
    public long Id { get; }
    public string Name { get; set; }
    public Folder? Parent { get; private set; }
    public long? ParentId { get; private set; }
    public IReadOnlyCollection<FolderPermission> Permissions => _permissions.Values;
    public int SortOrder { get; set; }
    public Guid Uid { get; }

    public void AddChild(Folder folder)
    {
        _children.Add(folder);
        folder.Parent = this;
        folder.ParentId = Id;
    }

    public void AddPermission(FolderPermission permission)
    {
        if (!_permissions.TryGetValue(permission.Uid, out var existing))
        {
            _permissions.Add(permission.Uid, permission);
            return;
        }

        foreach (var userUid in permission.UserUids)
        {
            existing.AddUser(userUid);
        }
    }

    /// <summary>
    /// Gets the highest level the user has on the folder, from its own permissions and those of its parents.
    /// </summary>
    /// <param name="userUid">The user's (or client's) uid.</param>
    /// <param name="environmentUid">The environment, or null for the folder itself and its default values. A
    /// permission limited to environments counts for those with its level, and for the folder with at most Read
    /// (see <see cref="FolderPermission.GetLevel"/>).</param>
    public PermissionLevel GetPermission(Guid userUid, Guid? environmentUid = null)
    {
        var level = PermissionLevel.None;

        var permissions = _permissions.Values.Where(p => p.UserUids.Contains(userUid));
        foreach (var permission in permissions)
        {
            level = GetHigherLevel(level, permission.GetLevel(environmentUid));
        }

        if (Parent != null)
        {
            var parentLevel = Parent.GetPermission(userUid, environmentUid);
            level = GetHigherLevel(level, parentLevel);
        }

        return level;
    }

    public void RemoveChild(Folder folder)
    {
        _children.Remove(folder);
        folder.Parent = null;
        folder.ParentId = null;
    }

    [SuppressMessage("Roslynator", "RCS1146:Use conditional access.", Justification = "Readability")]
    public void SetParent(Folder? parent)
    {
        Parent?._children.Remove(this);

        Parent = parent;
        ParentId = parent?.Id;

        parent?._children.Add(this);
    }

    private static PermissionLevel GetHigherLevel(PermissionLevel first, PermissionLevel second)
    {
        return (PermissionLevel)Math.Max((int)first, (int)second);
    }
}
