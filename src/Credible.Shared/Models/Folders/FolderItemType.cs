namespace Credible.Shared.Models.Folders;

/// <summary>
/// What a folder item is.
/// </summary>
public enum FolderItemType
{
    /// <summary>
    /// A secret that holds a text value.
    /// </summary>
    Value = 0,

    /// <summary>
    /// A secret that holds a file.
    /// </summary>
    File = 1,

    /// <summary>
    /// A transform.
    /// </summary>
    Transform = 2,
}
