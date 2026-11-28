namespace Credible.Shared.Models.Transforms;

/// <summary>
/// A transform the caller may read.
/// </summary>
/// <param name="Uid">The transform's uid.</param>
/// <param name="Name">The transform's name.</param>
/// <param name="Path">The transform's path: its folder's path and its name, e.g. <c>Apps/Web/appsettings</c>.</param>
public sealed record TransformListItem(Guid Uid, string Name, string Path);
