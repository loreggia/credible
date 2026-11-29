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
/// <param name="SkipRevoked">
/// If set, placeholders of revoked secret values are left as they are, with a warning, instead of failing the
/// transform.
/// </param>
/// <param name="FailOnExpired">If set, a placeholder of an expired secret value fails the transform instead of
/// adding a warning.</param>
public record ExecuteTransformRequest(
    string UidOrName,
    string Input,
    bool KeepVariables = false,
    string? Environment = null,
    bool SkipRevoked = false,
    bool FailOnExpired = false
);
