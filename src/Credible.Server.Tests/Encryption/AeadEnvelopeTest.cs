using System.Security.Cryptography;
using Credible.Server.Encryption;

namespace Credible.Server.Tests.Encryption;

public class AeadEnvelopeTest
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);

    [Test]
    public async Task Open_ReturnsTheSealedData()
    {
        var envelope = AeadEnvelope.Seal(Key, "secret"u8, "purpose"u8);

        await Assert.That(envelope.Length).IsEqualTo(6 + AeadEnvelope.Overhead);
        await Assert.That(AeadEnvelope.Open(Key, envelope, "purpose"u8)).IsEquivalentTo("secret"u8.ToArray());
    }

    [Test]
    public async Task Seal_UsesANewNonceEachTime()
    {
        var first = AeadEnvelope.Seal(Key, "secret"u8, "purpose"u8);
        var second = AeadEnvelope.Seal(Key, "secret"u8, "purpose"u8);

        await Assert.That(first.SequenceEqual(second)).IsFalse();
    }

    [Test]
    public async Task Open_AChangedEnvelope_Throws()
    {
        var envelope = AeadEnvelope.Seal(Key, "secret"u8, "purpose"u8);
        envelope[^1] ^= 1;

        await Assert.That(() => AeadEnvelope.Open(Key, envelope, "purpose"u8)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Open_WithAnotherPurposeOrKey_Throws()
    {
        var envelope = AeadEnvelope.Seal(Key, "secret"u8, "purpose"u8);

        await Assert.That(() => AeadEnvelope.Open(Key, envelope, "other"u8)).Throws<CryptographicException>();
        await Assert
            .That(() => AeadEnvelope.Open(RandomNumberGenerator.GetBytes(32), envelope, "purpose"u8))
            .Throws<CryptographicException>();
    }

    [Test]
    public async Task Open_TooShortOrAnUnknownVersion_Throws()
    {
        var envelope = AeadEnvelope.Seal(Key, "secret"u8, "purpose"u8);
        envelope[0] = 2;

        await Assert.That(() => AeadEnvelope.Open(Key, envelope, "purpose"u8)).Throws<CryptographicException>();
        await Assert.That(() => AeadEnvelope.Open(Key, new byte[5], "purpose"u8)).Throws<CryptographicException>();
    }
}
