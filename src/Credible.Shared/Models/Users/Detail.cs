using MediatR;

namespace Credible.Shared.Models.Users;

public record DetailRequest(Guid Uid) : IRequest<DetailResponse>;
public record DetailResponse(Guid Uid, string Email, IEnumerable<Guid> Groups);
