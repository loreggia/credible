namespace Credible.Shared.Models.Transforms;

/// <summary>
/// A request for executing a transform on the specified input.
/// </summary>
/// <param name="UidOrName">
/// The transform: its uid or its path (its folder's path and its name, e.g. <c>Apps/Web/appsettings</c>). A name
/// without a folder finds the transform if it's the only one with that name the caller may read.
/// </param>
/// <param name="Input">The content to transform.</param>
/// <param name="KeepVariables">
/// If set, secret placeholders (<c>${secret:Folder/Name}</c>) are left as they are instead of being replaced with
/// the secret values.
/// </param>
/// <param name="Environment">
/// The environment whose secret values replace the placeholders, by name; null for the default values.
/// </param>
public record ExecuteTransformRequest(
    string UidOrName,
    string Input,
    bool KeepVariables = false,
    string? Environment = null
);
