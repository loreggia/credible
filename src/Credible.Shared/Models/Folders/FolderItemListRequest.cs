namespace Credible.Shared.Models.Folders;

/// <summary>
/// Lists the secrets and transforms in a folder (not in its subfolders), ordered by name.
/// </summary>
/// <param name="FolderUid">The folder.</param>
public sealed record FolderItemListRequest(Guid FolderUid) : ListRequest<FolderItem>
{
    /// <summary>
    /// The environment for <see cref="FolderItem.ValueSource"/> and <see cref="FolderItem.File"/>, or null for the
    /// default values.
    /// </summary>
    public Guid? EnvironmentUid { get; init; }

    /// <summary>
    /// Lists only the secrets whose value for the environment has expired or expires soon.
    /// </summary>
    public bool ExpiringOnly { get; init; }
}
