using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record CreateFolderRequest(string Name, Guid? ParentUid, string? Icon) : IRequest<CreateFolderResponse>;
