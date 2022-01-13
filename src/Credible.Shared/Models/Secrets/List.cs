namespace Credible.Shared.Models.Secrets;

public sealed record ListRequest(Guid FolderUid, int? PageIndex, int? PageSize, string? Filter)
    : ListRequest<ListItem>(PageIndex, PageSize, Filter);

public sealed record ListItem(Guid Uid, string Name);
