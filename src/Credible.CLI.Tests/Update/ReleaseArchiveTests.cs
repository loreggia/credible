using System.Security.Cryptography;
using System.Text;
using Credible.CLI.Update;

namespace Credible.CLI.Tests.Update;

public sealed class ReleaseArchiveTests
{
    [Test]
    [Arguments("linux-x64", "credible-cli-linux-x64.tar.gz")]
    [Arguments("osx-arm64", "credible-cli-osx-arm64.tar.gz")]
    [Arguments("win-x64", "credible-cli-win-x64.zip")]
    public async Task GetFileName_IsTheReleaseAssetName(string runtime, string expected)
    {
        await Assert.That(ReleaseArchive.GetFileName(runtime)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("linux-x64")]
    [Arguments("win-x64")]
    public async Task ExtractExecutable_ReturnsTheExecutable(string runtime)
    {
        var archive = FakeReleaseServer.CreateArchive(runtime, "binary"u8.ToArray());

        var executable = ReleaseArchive.ExtractExecutable(archive, runtime);

        await Assert.That(Encoding.UTF8.GetString(executable)).IsEqualTo("binary");
    }

    [Test]
    public async Task ExtractExecutable_WithoutTheExecutable_Fails()
    {
        // the Windows archive where the Linux one is expected
        var archive = FakeReleaseServer.CreateArchive("linux-x64", "binary"u8.ToArray());

        var exception = Assert.Throws<CliException>(() => ReleaseArchive.ExtractExecutable(archive, "win-x64"));

        await Assert.That(exception.ExitCode).IsEqualTo(Globals.ExitCodes.UpdateFailed);
    }

    [Test]
    public async Task ExtractExecutable_OfNoArchive_Fails()
    {
        var exception = Assert.Throws<CliException>(() =>
            ReleaseArchive.ExtractExecutable("not an archive"u8.ToArray(), "linux-x64")
        );

        await Assert.That(exception.ExitCode).IsEqualTo(Globals.ExitCodes.UpdateFailed);
    }

    [Test]
    [Arguments("{0}  credible-cli-linux-x64.tar.gz\n")]
    [Arguments("{0} *credible-cli-linux-x64.tar.gz\r\n")]
    [Arguments("abc  credible-cli-win-x64.zip\n{0}  credible-cli-linux-x64.tar.gz\n")]
    public async Task VerifyChecksum_AcceptsAMatchingLine(string format)
    {
        var archive = "archive"u8.ToArray();
        var checksums = string.Format(format, Convert.ToHexStringLower(SHA256.HashData(archive)));

        ReleaseArchive.VerifyChecksum(archive, "credible-cli-linux-x64.tar.gz", Encoding.UTF8.GetBytes(checksums));

        await Assert.That(checksums).IsNotEmpty();
    }

    [Test]
    public async Task VerifyChecksum_ThatDoesNotMatch_Fails()
    {
        var checksums = Encoding.UTF8.GetBytes(
            $"{Convert.ToHexStringLower(SHA256.HashData("other"u8.ToArray()))}  credible-cli-linux-x64.tar.gz\n"
        );

        var exception = Assert.Throws<CliException>(() =>
            ReleaseArchive.VerifyChecksum("archive"u8.ToArray(), "credible-cli-linux-x64.tar.gz", checksums)
        );

        await Assert.That(exception.ExitCode).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(exception.Message).Contains("doesn't match");
    }

    [Test]
    public async Task VerifyChecksum_WithoutALine_Fails()
    {
        var exception = Assert.Throws<CliException>(() =>
            ReleaseArchive.VerifyChecksum(
                "archive"u8.ToArray(),
                "credible-cli-linux-x64.tar.gz",
                "abc  credible-cli-win-x64.zip\n"u8.ToArray()
            )
        );

        await Assert.That(exception.Message).Contains("no entry");
    }
}
