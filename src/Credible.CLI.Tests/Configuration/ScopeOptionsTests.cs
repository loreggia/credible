using Credible.CLI.Configuration;

namespace Credible.CLI.Tests.Configuration;

public class ScopeOptionsTests
{
    [Test]
    [Arguments(null, null)]
    [Arguments("", null)]
    [Arguments("/", null)]
    [Arguments(" / ", null)]
    [Arguments("MyApp", "MyApp")]
    [Arguments("/MyApp/Backend/", "MyApp/Backend")]
    public async Task Folder_IsTrimmed_AndSlashIsNone(string? value, string? expected)
    {
        var scope = new ScopeOptions { Folder = value };

        await Assert.That(scope.Folder).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Db", "MyApp/Db")]
    [Arguments("Sub/Db", "MyApp/Sub/Db")]
    [Arguments(" Db ", "MyApp/Db")]
    [Arguments("/Shared/Key", "Shared/Key")]
    [Arguments("/", "")]
    [Arguments("", "MyApp")]
    public async Task Resolve_InAScope(string path, string expected)
    {
        var scope = new ScopeOptions { Folder = "MyApp" };

        await Assert.That(scope.Resolve(path)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("App/Db", "App/Db")]
    [Arguments("/App/Db", "App/Db")]
    public async Task Resolve_WithoutAScope_IsThePath(string path, string expected)
    {
        await Assert.That(new ScopeOptions().Resolve(path)).IsEqualTo(expected);
    }

    [Test]
    public async Task ResolveTransform_KeepsAUid()
    {
        var scope = new ScopeOptions { Folder = "MyApp" };
        var uid = Guid.NewGuid().ToString();

        await Assert.That(scope.ResolveTransform(uid)).IsEqualTo(uid);
        await Assert.That(scope.ResolveTransform("settings")).IsEqualTo("MyApp/settings");
    }

    [Test]
    [Arguments("MyApp/Db", "Db")]
    [Arguments("myapp/Sub/Db", "Sub/Db")]
    [Arguments("Other/Db", "/Other/Db")]
    [Arguments("MyAppX/Db", "/MyAppX/Db")]
    public async Task Relativize_GivesBackWhatResolveTakes(string fullPath, string expected)
    {
        var scope = new ScopeOptions { Folder = "MyApp" };

        await Assert.That(scope.Relativize(fullPath)).IsEqualTo(expected);
        await Assert
            .That(scope.Resolve(scope.Relativize(fullPath)))
            .IsEqualTo(fullPath, StringComparison.OrdinalIgnoreCase);
    }

    [Test]
    public async Task Relativize_WithoutAScope_IsThePath()
    {
        await Assert.That(new ScopeOptions().Relativize("App/Db")).IsEqualTo("App/Db");
    }
}
