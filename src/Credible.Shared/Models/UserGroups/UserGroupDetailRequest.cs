using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record UserGroupDetailRequest(Guid Uid) : IRequest<UserGroupDetailResponse>;
