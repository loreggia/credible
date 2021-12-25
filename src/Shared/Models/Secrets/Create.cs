using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record CreateRequest(string Name, string Value) : IRequest<CreateResponse>;
public sealed record CreateResponse(long Id, string Name);
