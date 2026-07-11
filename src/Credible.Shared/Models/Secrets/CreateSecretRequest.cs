namespace Credible.Shared.Models.Secrets;

public sealed record CreateSecretRequest(Guid FolderUid, string Name, string? Value) : IFileUploadRequest
{
    public object? Files { get; set; }
}
