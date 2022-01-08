using MediatR;

namespace Credible.Shared.Models.UserGroups;

public record DeleteRequest(Guid Uid) : IRequest;
