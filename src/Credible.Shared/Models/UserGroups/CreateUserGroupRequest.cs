using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record CreateUserGroupRequest(string Name, IEnumerable<Guid>? Users) : IRequest<CreateUserGroupResponse>;
