using System.Security.Cryptography;
using Credible.Shared.Transport;
using Microsoft.AspNetCore.DataProtection;

namespace Credible.Server.Infrastructure.Transport;

/// <summary>
/// The session tickets of the transport encryption: the session key, protected with ASP.NET Core data protection
/// (shared by all instances, encrypted at rest with the KEK) until the session expires. The server keeps no state.
/// </summary>
public sealed class TransportSessions
{
    private const string Purpose = "Credible.Transport.Session.v1";

    private static readonly AsyncLocal<byte[]?> Current = new();

    private readonly ITimeLimitedDataProtector _protector;
    private readonly TimeProvider _timeProvider;

    public TransportSessions(IDataProtectionProvider dataProtection, TimeProvider timeProvider)
    {
        _protector = dataProtection.CreateProtector(Purpose).ToTimeLimitedDataProtector();
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// The session key of the current request, if it has a session (set by <see cref="TransportSessionMiddleware"/>).
    /// Ambient, so the JSON converter of the sensitive values (<see cref="SensitiveValueConverter"/>) gets it. Work that
    /// a request starts in the background (e.g. <c>Task.Run</c>) inherits it, so sensitive values it serializes are
    /// sealed for that request's client.
    /// </summary>
    public static byte[]? CurrentKey
    {
        get => Current.Value;
        internal set => Current.Value = value;
    }

    /// <summary>
    /// Creates the ticket of a session.
    /// </summary>
    /// <param name="key">The session key.</param>
    /// <returns>The ticket and when it expires.</returns>
    public (string Ticket, DateTimeOffset ExpiresAt) CreateTicket(byte[] key)
    {
        var expiresAt = _timeProvider.GetUtcNow() + TransportProtocol.SessionLifetime;
        return (TransportProtocol.ToBase64Url(_protector.Protect(key, expiresAt)), expiresAt);
    }

    /// <summary>
    /// Reads the session key from a ticket.
    /// </summary>
    /// <param name="ticket">The ticket.</param>
    /// <returns>The session key, or null if the ticket is invalid or expired.</returns>
    public byte[]? ReadTicket(string ticket)
    {
        if (TransportProtocol.FromBase64Url(ticket) is not { } data)
        {
            return null;
        }

        try
        {
            var key = _protector.Unprotect(data, out _);
            return key.Length == TransportProtocol.KeySize ? key : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
