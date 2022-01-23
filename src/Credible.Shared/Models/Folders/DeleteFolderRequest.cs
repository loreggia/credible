using MediatR;

namespace Credible.Shared.Models.Folders;

public record DeleteFolderRequest(Guid Uid) : IRequest;
