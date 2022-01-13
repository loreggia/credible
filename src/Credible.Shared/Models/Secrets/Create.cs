using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record CreateRequest(Guid FolderUid, string Name, string? Value) : IRequest<CreateResponse>;
public sealed record CreateResponse(Guid Uid, string Name);
