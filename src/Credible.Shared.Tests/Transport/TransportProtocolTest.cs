using System.Text.Json.Nodes;
using Credible.Shared.Transport;

namespace Credible.Shared.Tests.Transport;

public class TransportProtocolTest
{
    [Test]
    public async Task UnpackFile_ReturnsThePackedFile()
    {
        var packed = TransportProtocol.PackFile("text/plain; charset=utf-8", "content"u8);

        var (contentType, content) = TransportProtocol.UnpackFile(packed);

        await Assert.That(contentType).IsEqualTo("text/plain; charset=utf-8");
        await Assert.That(content).IsEquivalentTo("content"u8.ToArray());
    }

    [Test]
    [Arguments(new byte[] { })]
    [Arguments(new byte[] { 0 })]
    [Arguments(new byte[] { 0, 5, 1 })]
    public async Task UnpackFile_Invalid_Throws(byte[] packed)
    {
        await Assert.That(() => TransportProtocol.UnpackFile(packed)).Throws<FormatException>();
    }

    [Test]
    public async Task Base64Url_RoundTrips()
    {
        byte[] data = [0xfb, 0xff, 0x00, 0x3e, 0x3f];

        var encoded = TransportProtocol.ToBase64Url(data);

        await Assert.That(encoded).DoesNotContain("+").And.DoesNotContain("/").And.DoesNotContain("=");
        await Assert.That(TransportProtocol.FromBase64Url(encoded)).IsEquivalentTo(data);
        await Assert.That(TransportProtocol.FromBase64Url("not base64!")).IsNull();
    }

    [Test]
    public async Task AssociatedData_DiffersByDirection()
    {
        await Assert
            .That(TransportProtocol.AssociatedData(TransportDirection.Request))
            .IsNotEquivalentTo(TransportProtocol.AssociatedData(TransportDirection.Response));
    }

    [Test]
    public async Task SealedValue_IsAnObjectWithOneProperty()
    {
        var obj = TransportJson.CreateSealedValue([1, 2, 3]);

        await Assert.That(obj.ToJsonString()).IsEqualTo("""{"$sealed":"AQID"}""");
        await Assert.That(TransportJson.GetSealedValue(obj)).IsEqualTo("AQID");
        await Assert.That(TransportJson.GetSealedValue(new JsonObject { ["$sealed"] = "x", ["other"] = 1 })).IsNull();
        await Assert.That(TransportJson.GetSealedValue(new JsonObject { ["$sealed"] = 1 })).IsNull();
    }
}
