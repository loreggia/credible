namespace Credible.Shared.Models.Folders;

public record FolderListItem(Guid Uid, string Name, Guid? ParentUid, string? Icon, int SortOrder);
