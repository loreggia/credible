namespace Credible.Shared.Models.UserGroups;

public record UserGroupDetailResponse(Guid Uid, IEnumerable<Guid> Users);
