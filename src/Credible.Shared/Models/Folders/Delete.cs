using MediatR;

namespace Credible.Shared.Models.Folders;

public record FolderDeleteRequest(Guid Uid) : IRequest;
