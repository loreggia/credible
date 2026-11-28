namespace Credible.Shared.Models.Transforms;

/// <summary>
/// Lists the transforms the caller may read, ordered by path.
/// </summary>
public record TransformListRequest : ListRequest<TransformListItem>
{
    /// <summary>
    /// Only the transforms in this folder and its subfolders, by path (e.g. <c>Apps/Web</c>); null for all.
    /// </summary>
    public string? Folder { get; init; }
}
