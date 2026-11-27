using Credible.Shared.Models.Permissions;

namespace Credible.Shared.Models.Roles;

public record UpdateRoleRequest(Guid Uid, string Name, string? Description, IEnumerable<AreaPermission>? Permissions);
