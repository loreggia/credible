using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record UpdateRequest(Guid Uid, string Name, IEnumerable<Guid>? Users) : IRequest;
