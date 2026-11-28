namespace Credible.Shared.Models.Transforms;

/// <summary>
/// Creates a transform in a folder.
/// </summary>
/// <param name="FolderUid">The folder; its permissions decide who may read, run and change the transform.</param>
/// <param name="Name">The transform's name, unique in its folder.</param>
/// <param name="Steps">The steps, in the order they run.</param>
public sealed record CreateTransformRequest(
    Guid FolderUid,
    string Name,
    IEnumerable<CreateTransformRequest.TransformStep> Steps
)
{
    public sealed record TransformStep(string Name, string Type, Dictionary<string, string?>? Options);
}
