using MediatR;

namespace Credible.Shared.Models.Users;

public record UserDetailRequest(Guid Uid) : IRequest<UserDetailResponse>;
public record UserDetailResponse(Guid Uid, string Email, IEnumerable<Guid> Groups);
