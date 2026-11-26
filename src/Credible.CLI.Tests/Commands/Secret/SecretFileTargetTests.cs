using Credible.CLI.Commands.Secret;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Tests.Commands.Secret;

public class SecretFileTargetTests
{
    private static readonly SecretFile Cert = new(Guid.NewGuid(), "cert.pfx", "application/x-pkcs12", default);
    private static readonly SecretFile Key = new(Guid.NewGuid(), "key.pem", "application/x-pem-file", default);

    [Test]
    public async Task SelectFile_ByName_IgnoresCase()
    {
        var file = SecretFileTarget.SelectFile([Cert, Key], "KEY.PEM", out var error);

        await Assert.That(file).IsEqualTo(Key);
        await Assert.That(error).IsNull();
    }

    [Test]
    public async Task SelectFile_NoName_SingleFile()
    {
        var file = SecretFileTarget.SelectFile([Cert], null, out var error);

        await Assert.That(file).IsEqualTo(Cert);
        await Assert.That(error).IsNull();
    }

    [Test]
    public async Task SelectFile_NoName_SeveralFiles_ListsNames()
    {
        var file = SecretFileTarget.SelectFile([Cert, Key], null, out var error);

        await Assert.That(file).IsNull();
        await Assert.That(error).Contains("cert.pfx, key.pem");
    }

    [Test]
    public async Task SelectFile_UnknownName_ListsNames()
    {
        var file = SecretFileTarget.SelectFile([Cert, Key], "other.txt", out var error);

        await Assert.That(file).IsNull();
        await Assert.That(error).Contains("cert.pfx, key.pem");
    }

    [Test]
    public async Task SelectFile_NoFiles()
    {
        var file = SecretFileTarget.SelectFile([], null, out var error);

        await Assert.That(file).IsNull();
        await Assert.That(error).IsEqualTo("The secret has no files.");
    }

    [Test]
    public async Task GetOutputPath_NoOut_UsesCurrentDirectory()
    {
        var current = Path.GetTempPath();

        var path = SecretFileTarget.GetOutputPath("cert.pfx", null, current);

        await Assert.That(path).IsEqualTo(Path.Combine(current, "cert.pfx"));
    }

    [Test]
    public async Task GetOutputPath_ExistingDirectory_KeepsName()
    {
        var directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = SecretFileTarget.GetOutputPath("cert.pfx", directory, Path.GetTempPath());

            await Assert.That(path).IsEqualTo(Path.Combine(directory, "cert.pfx"));
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    [Test]
    public async Task GetOutputPath_TrailingSeparator_IsDirectory()
    {
        var current = Path.GetTempPath();

        var path = SecretFileTarget.GetOutputPath("cert.pfx", "new-dir/", current);

        await Assert.That(path).IsEqualTo(Path.GetFullPath(Path.Combine(current, "new-dir", "cert.pfx")));
    }

    [Test]
    public async Task GetOutputPath_FilePath_IsUsedAsIs()
    {
        var current = Path.GetTempPath();

        var path = SecretFileTarget.GetOutputPath("cert.pfx", "certs/app.pfx", current);

        await Assert.That(path).IsEqualTo(Path.GetFullPath(Path.Combine(current, "certs", "app.pfx")));
    }

    [Test]
    [Arguments("../../evil.txt")]
    [Arguments("/etc/evil.txt")]
    public async Task GetOutputPath_NameWithPath_StaysInTarget(string name)
    {
        var current = Path.GetTempPath();

        var path = SecretFileTarget.GetOutputPath(name, null, current);

        await Assert.That(path).IsEqualTo(Path.Combine(current, "evil.txt"));
    }

    [Test]
    [Arguments("")]
    [Arguments("..")]
    [Arguments("dir/")]
    public async Task GetOutputPath_InvalidName_Throws(string name)
    {
        await Assert
            .That(() => SecretFileTarget.GetOutputPath(name, null, Path.GetTempPath()))
            .Throws<ArgumentException>();
    }
}
