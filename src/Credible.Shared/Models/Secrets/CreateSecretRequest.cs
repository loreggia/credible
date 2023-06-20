using Microsoft.AspNetCore.Http;

namespace Credible.Shared.Models.Secrets;

public sealed record CreateSecretRequest(Guid FolderUid, string Name, string? Value) : IRequest<CreateSecretResponse>, IFileUploadRequest
{
    public IFormFileCollection? Files { get; set; }
}
