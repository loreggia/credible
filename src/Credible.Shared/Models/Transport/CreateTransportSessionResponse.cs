namespace Credible.Shared.Models.Transport;

/// <summary>
/// A started transport session.
/// </summary>
/// <param name="PublicKey">The server's ephemeral P-256 public key, an uncompressed point, base64 encoded.</param>
/// <param name="Session">The ticket, sent with every API call in
/// <see cref="Credible.Shared.Transport.TransportProtocol.SessionHeader"/>.</param>
/// <param name="ExpiresAt">When the session expires.</param>
public sealed record CreateTransportSessionResponse(string PublicKey, string Session, DateTimeOffset ExpiresAt);
