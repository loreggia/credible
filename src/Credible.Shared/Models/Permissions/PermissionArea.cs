namespace Credible.Shared.Models.Permissions;

/// <summary>
/// An area of the admin UI and API whose access is granted through roles. Folders and secrets use folder permissions;
/// the <see cref="Folders"/> area only controls creating root folders.
/// </summary>
public enum PermissionArea
{
    Transforms = 1,
    Clients = 2,
    Users = 3,
    UserGroups = 4,
    Audit = 5,
    Folders = 6,
}
