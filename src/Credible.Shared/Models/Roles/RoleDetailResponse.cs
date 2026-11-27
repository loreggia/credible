using Credible.Shared.Models.Permissions;

namespace Credible.Shared.Models.Roles;

public record RoleDetailResponse(Guid Uid, string Name, string? Description, IReadOnlyList<AreaPermission> Permissions);
