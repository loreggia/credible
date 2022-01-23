using MediatR;

namespace Credible.Shared.Models.Users;

public record UserDetailRequest(Guid Uid) : IRequest<UserDetailResponse>;
