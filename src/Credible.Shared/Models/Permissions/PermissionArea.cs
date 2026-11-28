namespace Credible.Shared.Models.Permissions;

/// <summary>
/// An area of the admin UI and API whose access is granted through roles. Folders, and the secrets and transforms in
/// them, use folder permissions; the <see cref="Folders"/> area only controls creating root folders, and
/// <see cref="Environments"/> only controls changing the list of environments, which everyone can read.
/// </summary>
public enum PermissionArea
{
    // 1 was Transforms, which are stored in folders now
    Clients = 2,
    Users = 3,
    UserGroups = 4,
    Audit = 5,
    Folders = 6,
    Environments = 7,
}
