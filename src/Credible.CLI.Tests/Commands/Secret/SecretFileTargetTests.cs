using Credible.CLI.Commands.Secret;

namespace Credible.CLI.Tests.Commands.Secret;

public class SecretFileTargetTests
{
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
