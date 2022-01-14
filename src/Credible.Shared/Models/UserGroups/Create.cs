using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record UserGroupCreateRequest(string Name, IEnumerable<Guid>? Users) : IRequest<UserGroupCreateResponse>;
public record UserGroupCreateResponse(Guid Uid, string Name);
