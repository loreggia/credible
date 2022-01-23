using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record UpdateUserGroupRequest(Guid Uid, string Name, IEnumerable<Guid>? Users) : IRequest;
