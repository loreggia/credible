using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record CreateUserGroupRequest(string Name, IEnumerable<Guid>? Users) : IRequest<CreateUserGroupResponse>;
public record CreateUserGroupResponse(Guid Uid, string Name);
