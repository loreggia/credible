namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The secret whose value was set.
/// </summary>
/// <param name="Uid">The secret.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Version">The version of the value: a new one, or the current one if the value didn't change.</param>
/// <param name="Created">Whether the secret was created.</param>
public sealed record SetSecretValueResponse(Guid Uid, string Name, int Version, bool Created);
