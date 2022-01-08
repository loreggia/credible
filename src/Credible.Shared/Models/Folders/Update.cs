using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record UpdateRequest(Guid Uid, string Name, Guid? ParentUid, string? Icon) : IRequest;
