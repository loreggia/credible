using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record DetailRequest(Guid Uid) : IRequest<DetailResponse>;
public record DetailResponse(Guid Uid, IEnumerable<Guid> Users);
