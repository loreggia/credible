namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Reads the value of a secret by its path.
/// </summary>
/// <param name="Path">The secret's path, <c>Folder/Sub/Name</c>.</param>
/// <param name="Environment">The environment's name: its override is returned if it has one, else the default
/// value. Null for the default value.</param>
public record GetSecretValueRequest(string Path, string? Environment = null);
