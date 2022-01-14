using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record FolderCreateRequest(string Name, Guid? ParentUid, string? Icon) : IRequest<FolderCreateResponse>;
public sealed record FolderCreateResponse(Guid Uid, string Name, Guid? ParentUid, string? Icon);
