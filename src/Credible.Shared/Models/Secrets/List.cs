namespace Credible.Shared.Models.Secrets;

public sealed record SecretListRequest(Guid FolderUid, int? PageIndex, int? PageSize, string? Filter)
    : ListRequest<SecretListItem>(PageIndex, PageSize, Filter);

public sealed record SecretListItem(Guid Uid, string Name);
