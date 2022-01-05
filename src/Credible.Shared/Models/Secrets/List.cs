namespace Credible.Shared.Models.Secrets;

public sealed record ListRequest : ListRequest<ListItem>
{
    public ListRequest(Guid folderId, ListRequest<ListItem> baseRequest)
        : base(baseRequest.Count, baseRequest.Offset, baseRequest.Filter)
    {
        FolderId = folderId;
    }

    public Guid FolderId { get; }
}

public sealed record ListItem(Guid Uid, string Name);
