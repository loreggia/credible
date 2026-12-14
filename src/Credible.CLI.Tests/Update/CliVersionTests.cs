using Credible.CLI.Update;

namespace Credible.CLI.Tests.Update;

public sealed class CliVersionTests
{
    [Test]
    [Arguments("1.2.3", "1.2.3")]
    [Arguments("v1.2.3", "1.2.3")]
    [Arguments("1.2.3+abc123", "1.2.3")]
    [Arguments("1.2.4-preview.0.5+abc123", "1.2.4-preview.0.5")]
    public async Task TryParse_ValidVersions(string text, string expected)
    {
        var parsed = CliVersion.TryParse(text, out var version);

        await Assert.That(parsed).IsTrue();
        await Assert.That(version!.ToString()).IsEqualTo(expected);
    }

    [Test]
    [Arguments("")]
    [Arguments("1.2")]
    [Arguments("1.2.3.4")]
    [Arguments("1.x.3")]
    [Arguments("1.2.3-")]
    [Arguments("1.2.3-a..b")]
    [Arguments("latest")]
    [Arguments("01.2.3")]
    [Arguments("1.2.03")]
    [Arguments("1.2.3-preview.01")]
    public async Task TryParse_InvalidVersions(string text)
    {
        await Assert.That(CliVersion.TryParse(text, out _)).IsFalse();
    }

    [Test]
    [Arguments("1.2.3", "1.2.4")]
    [Arguments("1.2.9", "1.10.0")]
    [Arguments("1.9.9", "2.0.0")]
    [Arguments("1.2.4-preview.0.5", "1.2.4")]
    [Arguments("1.2.4-preview.0.5", "1.2.4-preview.0.10")]
    [Arguments("1.2.4-alpha", "1.2.4-beta")]
    [Arguments("1.2.4-1", "1.2.4-alpha")]
    [Arguments("1.2.4-alpha", "1.2.4-alpha.1")]
    [Arguments("1.2.3", "1.2.4-preview.0.1")]
    [Arguments("1.2.4-preview.9999999999", "1.2.4-preview.10000000000")]
    public async Task CompareTo_OrdersBySemanticVersioning(string lower, string higher)
    {
        var low = FakeInstallation.Parse(lower);
        var high = FakeInstallation.Parse(higher);

        await Assert.That(low < high).IsTrue();
        await Assert.That(high > low).IsTrue();
        await Assert.That(low.Equals(high)).IsFalse();
    }

    [Test]
    public async Task Equals_IgnoresThePrefixAndTheMetadata()
    {
        await Assert.That(FakeInstallation.Parse("v1.2.3").Equals(FakeInstallation.Parse("1.2.3+abc"))).IsTrue();
    }
}
