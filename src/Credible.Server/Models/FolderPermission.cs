using Credible.Shared.Models.Permissions;

namespace Credible.Server.Models;

public class FolderPermission
{
    private readonly HashSet<Guid> _userUids = [];

    public FolderPermission(
        Guid uid,
        PermissionLevel level,
        PermissionType type,
        Guid objectUid,
        string objectName,
        params Guid[] userUids
    )
    {
        Uid = uid;
        Level = level;
        Type = type;
        ObjectUid = objectUid;
        ObjectName = objectName;

        if (type == PermissionType.User)
        {
            _userUids.Add(objectUid);
        }

        foreach (var userUid in userUids)
        {
            _userUids.Add(userUid);
        }
    }

    public PermissionLevel Level { get; }
    public string ObjectName { get; }
    public Guid ObjectUid { get; }
    public PermissionType Type { get; }
    public Guid Uid { get; }
    public IReadOnlyCollection<Guid> UserUids => _userUids;

    public void AddUser(Guid userUid)
    {
        _userUids.Add(userUid);
    }
}
