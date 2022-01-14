using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record UserGroupUpdateRequest(Guid Uid, string Name, IEnumerable<Guid>? Users) : IRequest;
