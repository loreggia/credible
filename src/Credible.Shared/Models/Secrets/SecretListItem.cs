namespace Credible.Shared.Models.Secrets;

/// <summary>
/// A secret in a folder's list, without its value.
/// </summary>
/// <param name="Uid">The secret's uid.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="ValueSource">Where its value comes from for the environment of the request.</param>
public sealed record SecretListItem(Guid Uid, string Name, SecretValueSource ValueSource = SecretValueSource.None);
