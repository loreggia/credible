using MediatR;

namespace Credible.Shared.Models.Users;

public record UserDeleteRequest(Guid Uid) : IRequest;
