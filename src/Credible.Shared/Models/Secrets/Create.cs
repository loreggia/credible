using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record CreateSecretRequest(Guid FolderUid, string Name, string? Value) : IRequest<CreateSecretResponse>;
public sealed record CreateSecretResponse(Guid Uid, string Name);
