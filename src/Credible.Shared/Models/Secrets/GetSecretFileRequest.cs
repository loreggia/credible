namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Downloads the file of a file secret.
/// </summary>
/// <param name="Uid">The secret's uid.</param>
/// <param name="Environment">The environment's name: its file is returned if it has one, else the default file. Null
/// for the default file.</param>
public record GetSecretFileRequest(Guid Uid, string? Environment = null);
