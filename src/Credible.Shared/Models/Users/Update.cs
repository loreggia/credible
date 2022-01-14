using MediatR;

namespace Credible.Shared.Models.Users;

public record UserUpdateRequest(Guid Uid, string Email, IEnumerable<Guid>? Groups) : IRequest;
