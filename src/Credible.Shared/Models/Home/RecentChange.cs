using Credible.Shared.Models.Secrets;

namespace Credible.Shared.Models.Home;

/// <summary>
/// A recent change, as the home page lists it.
/// </summary>
/// <param name="Date">When the change was made.</param>
/// <param name="Type">The kind of change, e.g. <c>Update</c>.</param>
/// <param name="Kind">What was changed.</param>
/// <param name="Table">The changed table.</param>
/// <param name="Name">
/// The name of what was changed, e.g. a secret's path or a client's name; for a permission, its folder's path. <c>null</c>
/// if it isn't known.
/// </param>
/// <param name="Exists">Whether what was changed still exists, so it can be opened.</param>
/// <param name="FolderUid">
/// The folder of a folder, secret, transform or permission that still exists, to open it on the secrets page.
/// </param>
/// <param name="ItemUid">The secret or transform that still exists.</param>
/// <param name="SecretKind">Whether the secret holds text or files.</param>
/// <param name="UserId">The ID of the user or client that made the change.</param>
/// <param name="UserName">
/// The email of the user or the name of the client that made the change, or <c>null</c> if it no longer exists.
/// </param>
public record RecentChange(
    DateTimeOffset Date,
    string Type,
    RecentChangeKind Kind,
    string? Table,
    string? Name,
    bool Exists,
    Guid? FolderUid,
    Guid? ItemUid,
    SecretKind? SecretKind,
    string UserId,
    string? UserName
);
