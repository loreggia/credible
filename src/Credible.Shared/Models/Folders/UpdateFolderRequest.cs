using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record UpdateFolderRequest(Guid Uid, string Name, Guid? ParentUid, string? Icon) : IRequest;
