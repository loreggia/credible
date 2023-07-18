namespace Credible.Shared.Models.Secrets;

public sealed record UpdateSecretRequest(Guid Uid, string Name, string? Value, IEnumerable<Guid>? DeletedFiles) : IRequest, IFileUploadRequest
{
    public object? Files { get; set; }
}
