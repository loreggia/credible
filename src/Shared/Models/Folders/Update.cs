using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record UpdateRequest(Guid Uid, string Name, Guid? ParentUid) : IRequest;
