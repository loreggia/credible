using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record UserGroupDeleteRequest(Guid Uid) : IRequest;
