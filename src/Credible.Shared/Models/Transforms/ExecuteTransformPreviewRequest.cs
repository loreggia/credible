namespace Credible.Shared.Models.Transforms;

/// <summary>
/// Runs steps that aren't saved yet on an input, e.g. while a transform is edited.
/// </summary>
/// <param name="Input">The content to transform.</param>
/// <param name="Steps">The steps, in the order they run.</param>
public record ExecuteTransformPreviewRequest(
    string Input,
    IEnumerable<ExecuteTransformPreviewRequest.TransformPreviewStep> Steps
)
{
    /// <summary>
    /// Whether secret placeholders are replaced with the values of the secrets, read with the caller's permissions.
    /// If not set, they're left as they are.
    /// </summary>
    public bool ReplaceSecrets { get; init; }

    /// <summary>
    /// The environment whose secret values replace the placeholders; null for the default values.
    /// </summary>
    public Guid? EnvironmentUid { get; init; }

    /// <summary>
    /// The folder of the transform, for placeholders without a folder (<c>${secret:Name}</c>).
    /// </summary>
    public Guid? FolderUid { get; init; }

    public sealed record TransformPreviewStep(string Type, Dictionary<string, string?> Options);
}
