using MediatR;

namespace Credible.Shared.Models.Folders;

public record DeleteRequest(Guid Uid) : IRequest;
