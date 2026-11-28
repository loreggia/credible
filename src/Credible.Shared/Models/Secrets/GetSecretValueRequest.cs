namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Reads the value of a secret by its path.
/// </summary>
/// <param name="Path">The secret's path, <c>Folder/Sub/Name</c>.</param>
/// <param name="Environment">The environment's name: its override is returned if it has one, else the default
/// value. Null for the default value.</param>
/// <param name="Version">A version of the value to read instead of the current one (see
/// <see cref="GetSecretVersionRequest"/>), or null.</param>
public record GetSecretValueRequest(string Path, string? Environment = null, int? Version = null);
