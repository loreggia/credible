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

    /// <summary>
    /// The environments the permission is limited to; empty for every environment.
    /// </summary>
    public IReadOnlySet<Guid> EnvironmentUids { get; init; } = new HashSet<Guid>();

    public PermissionLevel Level { get; }
    public string ObjectName { get; }
    public Guid ObjectUid { get; }
    public PermissionType Type { get; }
    public Guid Uid { get; }
    public IReadOnlyCollection<Guid> UserUids => _userUids;

    /// <summary>
    /// Gets the level the permission grants for an environment: its level if it isn't limited or lists the
    /// environment. Outside its environments, and for the folder itself, a limited permission grants at most Read.
    /// </summary>
    /// <param name="environmentUid">The environment, or null for the folder and its default values.</param>
    public PermissionLevel GetLevel(Guid? environmentUid)
    {
        if (EnvironmentUids.Count == 0 || (environmentUid is { } uid && EnvironmentUids.Contains(uid)))
        {
            return Level;
        }

        return environmentUid == null && Level >= PermissionLevel.Read ? PermissionLevel.Read : PermissionLevel.None;
    }

    public void AddUser(Guid userUid)
    {
        _userUids.Add(userUid);
    }
}
