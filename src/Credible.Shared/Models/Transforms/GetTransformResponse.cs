namespace Credible.Shared.Models.Transforms;

/// <summary>
/// A transform with its steps.
/// </summary>
/// <param name="Uid">The transform's uid.</param>
/// <param name="Name">The transform's name.</param>
/// <param name="Steps">The steps, in the order they run.</param>
/// <param name="FolderUid">The folder the transform is stored in.</param>
/// <param name="Path">The transform's path: its folder's path and its name, e.g. <c>Apps/Web/appsettings</c>.</param>
public record GetTransformResponse(
    Guid Uid,
    string Name,
    IReadOnlyList<GetTransformResponse.TransformStep> Steps,
    Guid FolderUid,
    string Path
)
{
    public sealed record TransformStep(
        Guid Uid,
        string Type,
        string? Name,
        IReadOnlyDictionary<string, string?>? Options
    );
}
