namespace Credible.Shared.Models.Home;

/// <summary>
/// What a recent change was made to.
/// </summary>
public enum RecentChangeKind
{
    /// <summary>
    /// Something without a page of its own.
    /// </summary>
    Other = 0,
    Folder = 1,

    /// <summary>
    /// A secret or one of its values.
    /// </summary>
    Secret = 2,
    Transform = 3,
    Environment = 4,
    Client = 5,
    User = 6,
    UserGroup = 7,
    Role = 8,

    /// <summary>
    /// A permission on a folder.
    /// </summary>
    Permission = 9,
    Setting = 10,
}
