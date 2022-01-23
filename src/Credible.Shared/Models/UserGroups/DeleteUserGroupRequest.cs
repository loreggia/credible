using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record DeleteUserGroupRequest(Guid Uid) : IRequest;
