namespace Credible.Shared.Models.Folders;

public sealed record CreateFolderResponse(Guid Uid, string Name, Guid? ParentUid, string? Icon, int SortOrder);
