using Credible.Shared.Models.Permissions;

namespace Credible.Shared.Models.Roles;

public record CreateRoleRequest(string Name, string? Description, IEnumerable<AreaPermission>? Permissions);
