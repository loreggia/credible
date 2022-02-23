namespace Credible.Shared.Models.Secrets;

public sealed record SecretListRequest(Guid FolderUid) : ListRequest<SecretListItem>;
