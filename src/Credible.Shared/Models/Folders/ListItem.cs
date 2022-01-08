namespace Credible.Shared.Models.Folders;

public record ListItem(Guid Uid, string Name, Guid? ParentUid, string? Icon);
