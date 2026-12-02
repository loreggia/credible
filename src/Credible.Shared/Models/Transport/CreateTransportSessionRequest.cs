namespace Credible.Shared.Models.Transport;

/// <summary>
/// Starts a transport session (see <see cref="Credible.Shared.Transport.TransportProtocol"/>).
/// </summary>
/// <param name="PublicKey">The client's ephemeral P-256 public key, an uncompressed point, base64 encoded.</param>
public sealed record CreateTransportSessionRequest(string PublicKey);
