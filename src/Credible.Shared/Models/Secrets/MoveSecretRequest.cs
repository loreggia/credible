namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Moves a secret to another folder, renames it, or both. Its values and versions stay with it.
/// </summary>
/// <param name="Uid">The secret.</param>
/// <param name="FolderUid">The folder to move it to, or null to keep its folder.</param>
/// <param name="Name">The new name, or null to keep its name.</param>
public sealed record MoveSecretRequest(Guid Uid, Guid? FolderUid = null, string? Name = null);
