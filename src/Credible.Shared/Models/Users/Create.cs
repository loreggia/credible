using MediatR;

namespace Credible.Shared.Models.Users;

public record CreateRequest(string Email) : IRequest<CreateResponse>;

public record CreateResponse(Guid Uid, string Email, string Password);
