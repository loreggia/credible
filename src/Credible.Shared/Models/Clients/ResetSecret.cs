using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record ClientResetSecretRequest(string Id) : IRequest<ClientResetSecretResponse>;

public sealed record ClientResetSecretResponse(string ClientSecret);
