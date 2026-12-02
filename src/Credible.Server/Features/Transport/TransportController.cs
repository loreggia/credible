using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transport;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Transport;

/// <summary>
/// The handshake of the transport encryption, which clients do before signing in too (e.g. the admin UI's public
/// settings), so it's anonymous.
/// </summary>
public class TransportController : ApiController
{
    [HttpPost("Sessions")]
    [AllowAnonymous]
    public Task<CreateTransportSessionResponse> CreateSessionAsync(
        [FromBody] CreateTransportSessionRequest request,
        [FromServices] CreateTransportSession.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return handler.HandleAsync(request, cancellationToken);
    }
}
