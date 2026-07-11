namespace Credible.Shared.Models.UserGroups;

public record UserGroupDetailResponse(Guid Uid, string Name, IReadOnlyList<Guid> Users);
