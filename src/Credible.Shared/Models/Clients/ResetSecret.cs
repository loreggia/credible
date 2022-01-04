using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record ResetSecretRequest(string Id) : IRequest<ResetSecretResponse>;

public sealed record ResetSecretResponse(string ClientSecret);