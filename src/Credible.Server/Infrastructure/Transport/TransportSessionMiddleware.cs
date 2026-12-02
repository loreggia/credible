using Credible.Shared.Models;
using Credible.Shared.Transport;

namespace Credible.Server.Infrastructure.Transport;

/// <summary>
/// Reads the transport session of an API call (<see cref="TransportProtocol.SessionHeader"/>) and keeps its key for
/// the request (<see cref="TransportSessions.CurrentKey"/>). A ticket that's invalid or expired is refused with a 400
/// and <see cref="TransportProtocol.Errors.Session"/>, so the client starts a new session and sends the request again.
/// </summary>
public sealed class TransportSessionMiddleware : IMiddleware
{
    private readonly TransportSessions _sessions;

    public TransportSessionMiddleware(TransportSessions sessions)
    {
        _sessions = sessions;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (
            !context.Request.Path.StartsWithSegments("/api")
            || !context.Request.Headers.TryGetValue(TransportProtocol.SessionHeader, out var tickets)
        )
        {
            await next(context);
            return;
        }

        if (tickets.Count != 1 || _sessions.ReadTicket(tickets[0]!) is not { } key)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.Headers[TransportProtocol.ErrorHeader] = TransportProtocol.Errors.Session;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse("The transport session is invalid or expired: start a new one.")
            );
            return;
        }

        // flows into the rest of the request only: setting an AsyncLocal in an async method doesn't change the caller's
        TransportSessions.CurrentKey = key;
        await next(context);
    }
}
