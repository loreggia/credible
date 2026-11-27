namespace Credible.Shared.Models.UserGroups;

public record UpdateUserGroupRequest(Guid Uid, string Name, IEnumerable<Guid>? Users, IEnumerable<Guid>? Roles = null);
