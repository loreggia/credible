using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record CreateRequest(string Name, Guid? ParentUid, string? Icon) : IRequest<CreateResponse>;
public sealed record CreateResponse(Guid Uid, string Name, Guid? ParentUid, string? Icon);
