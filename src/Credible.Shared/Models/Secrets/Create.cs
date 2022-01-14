using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record SecretCreateRequest(Guid FolderUid, string Name, string? Value) : IRequest<SecretCreateResponse>;
public sealed record SecretCreateResponse(Guid Uid, string Name);
