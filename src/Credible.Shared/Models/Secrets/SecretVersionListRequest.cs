namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Lists the versions of a secret's value, newest first, without the values.
/// </summary>
/// <param name="SecretUid">The secret.</param>
public sealed record SecretVersionListRequest(Guid SecretUid) : ListRequest<SecretVersionListItem>
{
    /// <summary>
    /// The environment's name: the versions of its override if it has any, else those of the default value. Null for
    /// the default value.
    /// </summary>
    public string? Environment { get; init; }
}
