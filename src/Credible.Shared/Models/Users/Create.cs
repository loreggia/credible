using MediatR;

namespace Credible.Shared.Models.Users;

public record UserCreateRequest(string Email, IEnumerable<Guid>? Groups) : IRequest<UserCreateResponse>;

public record UserCreateResponse(Guid Uid, string Email, string Password);
