using System.Security.Cryptography;
using Credible.Server.UI.Utilities;
using Credible.Shared.Transport;
using Credible.Tests.Common;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Tests.Utilities;

/// <summary>
/// The admin UI's transport session: the handshake goes to the server, the crypto to the WebCrypto module.
/// </summary>
public class TransportSessionServiceTest : UiTest
{
    private readonly FakeTransportServer _server = new();

    private TransportSessionService CreateService() => new(new ClientFactory(_server), Context.JSInterop.JSRuntime);

    [Test]
    public async Task GetAsync_DoesTheHandshake_AndDerivesTheKeyInTheModule()
    {
        using var clientKey = TransportCrypto.CreateKeyPair();
        var clientPublic = TransportCrypto.ExportPublicKey(clientKey);
        var module = Context.JSInterop.SetupModule(TransportSessionService.ModulePath);
        module
            .Setup<TransportSessionService.KeyPair>("createKeyPair")
            .SetResult(new TransportSessionService.KeyPair("pair-1", clientPublic));
        var derive = module.SetupVoid("deriveSession", _ => true);
        derive.SetVoidResult();
        var seal = module.Setup<byte[]>("seal", _ => true);
        seal.SetResult([1, 2, 3]);
        await using var service = CreateService();

        var session = await service.GetAsync();
        var again = await service.GetAsync();
        var sealedValue = await session.SealAsync([9], TransportDirection.Request);

        await Assert.That(session.Ticket).IsEqualTo("ticket-1");
        await Assert.That(again).IsSameReferenceAs(session);
        await Assert.That(_server.Handshakes).IsEqualTo(1);

        var deriveCall = derive.Invocations.Single();
        await Assert.That(deriveCall.Arguments[0]).IsEqualTo("pair-1");
        await Assert.That((byte[])deriveCall.Arguments[1]!).IsEquivalentTo(clientPublic);
        await Assert.That(((byte[])deriveCall.Arguments[2]!).Length).IsEqualTo(TransportProtocol.PublicKeySize);
        await Assert.That((byte[])deriveCall.Arguments[3]!).IsEquivalentTo(TransportProtocol.KeyInfo.ToArray());

        await Assert.That(sealedValue).IsEquivalentTo(new byte[] { 1, 2, 3 });
        var sealCall = seal.Invocations.Single();
        await Assert.That(sealCall.Arguments[0]).IsEqualTo("pair-1");
        await Assert
            .That((byte[])sealCall.Arguments[1]!)
            .IsEquivalentTo(TransportProtocol.AssociatedData(TransportDirection.Request));
    }

    [Test]
    public async Task RenewAsync_DoesANewHandshake()
    {
        using var clientKey = TransportCrypto.CreateKeyPair();
        var module = Context.JSInterop.SetupModule(TransportSessionService.ModulePath);
        module
            .Setup<TransportSessionService.KeyPair>("createKeyPair")
            .SetResult(new TransportSessionService.KeyPair("pair", TransportCrypto.ExportPublicKey(clientKey)));
        module.SetupVoid("deriveSession", _ => true).SetVoidResult();
        var forget = module.SetupVoid("forget", _ => true);
        forget.SetVoidResult();
        await using var service = CreateService();

        var first = await service.GetAsync();
        var renewed = await service.RenewAsync(first);

        await Assert.That(renewed.Ticket).IsEqualTo("ticket-2");
        await Assert.That(await service.GetAsync()).IsSameReferenceAs(renewed);
        // the replaced session's key is kept for the responses still on their way
        await Assert.That(forget.Invocations.Count).IsEqualTo(0);

        await service.RenewAsync(renewed);

        await Assert.That(forget.Invocations.Count).IsEqualTo(1);
    }

    [Test]
    public async Task FailedHandshake_ForgetsTheKeyPair()
    {
        using var clientKey = TransportCrypto.CreateKeyPair();
        var module = Context.JSInterop.SetupModule(TransportSessionService.ModulePath);
        module
            .Setup<TransportSessionService.KeyPair>("createKeyPair")
            .SetResult(new TransportSessionService.KeyPair("pair", TransportCrypto.ExportPublicKey(clientKey)));
        var forget = module.SetupVoid("forget", _ => true);
        forget.SetVoidResult();
        await using var service = new TransportSessionService(
            new ClientFactory(new FailingHandler()),
            Context.JSInterop.JSRuntime
        );

        await Assert.ThrowsAsync<HttpRequestException>(async () => await service.GetAsync());

        await Assert.That(forget.Invocations.Single().Arguments[0]).IsEqualTo("pair");
    }

    [Test]
    public async Task FailingCrypto_IsACryptographicException()
    {
        using var clientKey = TransportCrypto.CreateKeyPair();
        var module = Context.JSInterop.SetupModule(TransportSessionService.ModulePath);
        module
            .Setup<TransportSessionService.KeyPair>("createKeyPair")
            .SetResult(new TransportSessionService.KeyPair("pair", TransportCrypto.ExportPublicKey(clientKey)));
        module.SetupVoid("deriveSession", _ => true).SetVoidResult();
        module.Setup<byte[]>("open", _ => true).SetException(new JSException("OperationError"));
        await using var service = CreateService();

        var session = await service.GetAsync();

        await Assert.ThrowsAsync<CryptographicException>(async () =>
            await session.OpenAsync([1, 2, 3], TransportDirection.Response)
        );
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }

    private sealed class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false) { BaseAddress = new Uri("https://server/api/v1/") };
    }
}
