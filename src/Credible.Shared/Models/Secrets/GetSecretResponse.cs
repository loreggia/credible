namespace Credible.Shared.Models.Secrets;

public sealed record GetSecretResponse(
    Guid Uid,
    Guid FolderUid,
    string Name,
    string? Value,
    IReadOnlyList<SecretFile> Files
);

public sealed record SecretFile(Guid Uid, string Name, string ContentType, DateTimeOffset UploadDate);
