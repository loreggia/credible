using MediatR;

namespace Credible.Shared.Models.Users;

public record CreateRequest(string Name, string Email) : IRequest<CreateResponse>;

public record CreateResponse(Guid Uid, string UserName, string Email);
