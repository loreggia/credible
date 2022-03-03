using MediatR;
using Microsoft.AspNetCore.Http;

namespace Credible.Shared.Models.Secrets;

public sealed record UpdateSecretRequest(Guid Uid, string Name, string? Value, IEnumerable<Guid>? DeletedFiles) : IFileUploadRequest<Unit>
{
    public IFormFileCollection? Files { get; set; }
}
