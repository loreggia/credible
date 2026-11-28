namespace Credible.Shared.Models.Secrets;

public sealed record SecretListRequest(Guid FolderUid) : ListRequest<SecretListItem>
{
    /// <summary>
    /// The environment for <see cref="SecretListItem.ValueSource"/>, or null for the default values.
    /// </summary>
    public Guid? EnvironmentUid { get; init; }
}
