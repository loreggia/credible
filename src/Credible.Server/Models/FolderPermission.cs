using Credible.Shared.Models.Permissions;

namespace Credible.Server.Models;

public class FolderPermission
{
    public FolderPermission(Guid uid, PermissionLevel level, PermissionType type, Guid objectUid, string objectName)
    {
        Uid = uid;
        Level = level;
        Type = type;
        ObjectUid = objectUid;
        ObjectName = objectName;

        if (type == PermissionType.User)
        {
            UserUids.Add(objectUid);
        }
    }

    public PermissionLevel Level { get; }
    public string ObjectName { get; }
    public Guid ObjectUid { get; }
    public PermissionType Type { get; }
    public Guid Uid { get; }
    public HashSet<Guid> UserUids { get; } = new();
}
