using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record CreateRequest(string Name, IEnumerable<Guid>? Users) : IRequest<CreateResponse>;
public record CreateResponse(Guid Uid, string Name);
