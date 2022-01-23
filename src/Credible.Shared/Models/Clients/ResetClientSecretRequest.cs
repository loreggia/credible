using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record ResetClientSecretRequest(string Id) : IRequest<ResetClientSecretResponse>;
