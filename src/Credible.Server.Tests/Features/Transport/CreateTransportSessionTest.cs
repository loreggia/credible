using Credible.Server.Features.Transport;
using Credible.Server.Infrastructure.Transport;
using Credible.Shared.Models.Transport;
using Credible.Shared.Transport;
using Microsoft.AspNetCore.DataProtection;

namespace Credible.Server.Tests.Features.Transport;

public class CreateTransportSessionTest
{
    private readonly TransportSessions _sessions = new(new EphemeralDataProtectionProvider(), TimeProvider.System);

    private CreateTransportSession.Handler Handler => new(_sessions, new CreateTransportSession.RequestValidator());

    [Test]
    public async Task Handshake_GivesBothSidesTheSameKey_InTheTicket()
    {
        using var client = TransportCrypto.CreateKeyPair();
        var clientPublic = TransportCrypto.ExportPublicKey(client);

        var response = await Handler.HandleAsync(
            new CreateTransportSessionRequest(Convert.ToBase64String(clientPublic))
        );

        var serverPublic = Convert.FromBase64String(response.PublicKey);
        var key = TransportCrypto.DeriveSessionKey(client, serverPublic, clientPublic, serverPublic);
        await Assert.That(_sessions.ReadTicket(response.Session)).IsEquivalentTo(key);
        await Assert.That(response.ExpiresAt).IsGreaterThan(DateTimeOffset.UtcNow.AddHours(11));
        // the ticket doesn't hold the key in plain text
        await Assert.That(TransportProtocol.FromBase64Url(response.Session)!.AsSpan().IndexOf(key)).IsEqualTo(-1);
    }

    [Test]
    [Arguments("not base64")]
    [Arguments("AAAA")]
    public async Task InvalidPublicKey_IsRefused(string publicKey)
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateTransportSessionRequest(publicKey))
        );
    }

    [Test]
    public async Task PointNotOnTheCurve_IsABadRequest()
    {
        var point = new byte[TransportProtocol.PublicKeySize];
        point[0] = 0x04;
        point[1] = 1;

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new CreateTransportSessionRequest(Convert.ToBase64String(point)))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ForeignTicket_IsInvalid()
    {
        var other = new TransportSessions(new EphemeralDataProtectionProvider(), TimeProvider.System);
        var (ticket, _) = other.CreateTicket(new byte[32]);

        await Assert.That(_sessions.ReadTicket(ticket)).IsNull();
        await Assert.That(_sessions.ReadTicket("not a ticket")).IsNull();
    }
}
