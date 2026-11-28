namespace Credible.Shared.Models.Secrets;

/// <summary>
/// A secret with its values.
/// </summary>
/// <param name="Uid">The secret's uid.</param>
/// <param name="FolderUid">The folder.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The default value, or null for none.</param>
/// <param name="Files">The secret's files.</param>
/// <param name="Overrides">The values overridden per environment, in the environments' order.</param>
public sealed record GetSecretResponse(
    Guid Uid,
    Guid FolderUid,
    string Name,
    string? Value,
    IReadOnlyList<SecretFile> Files,
    IReadOnlyList<SecretEnvironmentValue>? Overrides = null
);

public sealed record SecretFile(Guid Uid, string Name, string ContentType, DateTimeOffset UploadDate);

/// <summary>
/// A value overridden for an environment.
/// </summary>
/// <param name="EnvironmentUid">The environment's uid.</param>
/// <param name="EnvironmentName">The environment's name.</param>
/// <param name="Value">The value for the environment.</param>
public sealed record SecretEnvironmentValue(Guid EnvironmentUid, string EnvironmentName, string? Value);
