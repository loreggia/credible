using System.Text;
using Credible.CLI.Configuration;
using Credible.CLI.Manifest;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// The scope of the paths: the <c>scope</c> of <c>credible.json</c>, <c>CREDIBLE_SCOPE</c> and <c>--scope</c>.
/// </summary>
[NotInParallel(nameof(CommandTests))]
public class ScopeCommandTests
{
    private CliTestHost _host = null!;

    [Before(Test)]
    public void SetUp()
    {
        _host = new CliTestHost();
        _host.Api.AddSecret("App/Db", "db password");
        _host.Api.AddSecret("App/Sub/Key", "sub key");
        _host.Api.AddSecret("Shared/Key", "shared key");
        _host.Api.AddSecret("Other/Db", "other password");
    }

    [After(Test)]
    public void TearDown() => _host.Dispose();

    // manifest

    [Test]
    public async Task Export_ManifestPaths_AreRelativeToTheScope_OrAbsolute()
    {
        await WriteManifestAsync(
            """{ "scope": "App", "env": { "DB": "Db", "SUB": "Sub/Key", "SHARED": "/Shared/Key" } }"""
        );

        var exitCode = await _host.RunAsync("export");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("DB='db password'\nSUB='sub key'\nSHARED='shared key'\n");
    }

    [Test]
    public async Task Run_EnvOption_IsRelativeToTheScope()
    {
        await WriteManifestAsync("""{ "scope": "App" }""");

        var exitCode = await _host.RunAsync("run", "--env", "DB=Db", "--", "tool");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Processes.Runs.Single().Environment["DB"]).IsEqualTo("db password");
    }

    [Test]
    public async Task Export_MissingSecret_LogsTheResolvedPath()
    {
        await WriteManifestAsync("""{ "scope": "App", "env": { "X": "Missing" } }""");

        var exitCode = await _host.RunAsync("export");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.SecretNotFound);
        await Assert.That(_host.Logs.Errors.Single()).Contains("App/Missing");
    }

    [Test]
    public async Task Pull_FilesAndTransforms_AreRelativeToTheScope()
    {
        _host.Api.AddFileSecret("App/Cert", "cert.pfx", [1, 2, 3]);
        _host.Api.Transforms["App/settings"] = new ExecuteTransformResponse(true, "out");
        await File.WriteAllTextAsync(_host.PathIn("a.json"), "in");
        await WriteManifestAsync(
            """
            {
              "scope": "App",
              "files": [{ "secret": "Cert", "path": "app.pfx" }],
              "transforms": [{ "transform": "settings", "file": "a.json" }]
            }
            """
        );

        var exitCode = await _host.RunAsync("pull");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(await File.ReadAllBytesAsync(_host.PathIn("app.pfx"))).IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert.That(_host.Api.TransformRequests.Single().UidOrName).IsEqualTo("App/settings");
    }

    [Test]
    public async Task Scope_VariableAndOption_WinOverTheManifest()
    {
        await WriteManifestAsync("""{ "scope": "Shared", "env": { "DB": "Db" } }""");

        _host.Configuration[ScopeOptions.Variable] = "Other";
        var variable = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await variable.RunAsync("export");
        await Assert.That(variable.Stdout).IsEqualTo("DB='other password'\n");

        var option = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await option.RunAsync("export", "--scope", "App");
        await Assert.That(option.Stdout).IsEqualTo("DB='db password'\n");
    }

    [Test]
    public async Task Scope_Slash_TurnsItOff()
    {
        await WriteManifestAsync("""{ "scope": "Shared", "env": { "DB": "App/Db" } }""");

        var exitCode = await _host.RunAsync("export", "--scope", "/");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("DB='db password'\n");
    }

    // commands

    [Test]
    public async Task SecretGet_IsRelativeToTheScope()
    {
        var exitCode = await _host.RunAsync("secret", "get", "--scope", "App", "--secret", "Sub/Key");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("sub key");
    }

    [Test]
    public async Task SecretGet_AbsolutePath_IgnoresTheScope()
    {
        _host.Configuration[ScopeOptions.Variable] = "App";

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "/Shared/Key");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("shared key");
    }

    [Test]
    public async Task Transform_PathIsRelativeToTheScope_AUidIsNot()
    {
        var uid = Guid.NewGuid().ToString();
        _host.Api.Transforms["App/settings"] = new ExecuteTransformResponse(true, "out");
        _host.Api.Transforms[uid] = new ExecuteTransformResponse(true, "out");
        await File.WriteAllTextAsync(_host.PathIn("a.json"), "in");
        _host.Configuration[ScopeOptions.Variable] = "App";
        var file = _host.PathIn("a.json");

        await Assert.That(await _host.RunAsync("transform", "-t", "settings", "-f", file)).IsEqualTo(0);
        await Assert.That(await _host.RunAsync("transform", "-t", uid, "-f", file)).IsEqualTo(0);

        await Assert
            .That(_host.Api.TransformRequests.Select(r => r.UidOrName))
            .IsEquivalentTo(new[] { "App/settings", uid });
    }

    // list

    [Test]
    public async Task FolderList_ListsTheScopesSubfolders_Relative()
    {
        var app = _host.Api.AddFolder("App");
        var sub = _host.Api.AddFolder("Sub", app);
        _host.Api.AddFolder("Deep", sub);
        _host.Api.AddFolder("Other");
        _host.Configuration[ScopeOptions.Variable] = "app";

        var exitCode = await _host.RunAsync("folder", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Sub\nSub/Deep\n");
    }

    [Test]
    public async Task FolderList_MissingScope_IsFolderNotFound()
    {
        _host.Api.AddFolder("Other");
        _host.Configuration[ScopeOptions.Variable] = "App";

        var exitCode = await _host.RunAsync("folder", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FolderNotFound);
        await Assert.That(_host.Logs.Errors.Single()).Contains("App");
    }

    [Test]
    public async Task SecretList_WithoutFolder_ListsTheScopeAndItsSubfolders_Relative()
    {
        var app = _host.Api.AddFolder("App", null, "Db");
        _host.Api.AddFolder("Sub", app, "Key");
        _host.Api.AddFolder("Other", null, "Db");
        _host.Configuration[ScopeOptions.Variable] = "App";

        var exitCode = await _host.RunAsync("secret", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Db\nSub/Key\n");
    }

    [Test]
    public async Task SecretList_Folder_IsRelativeToTheScope_OrAbsolute()
    {
        var app = _host.Api.AddFolder("App", null, "Db");
        _host.Api.AddFolder("Sub", app, "Key");
        _host.Api.AddFolder("Other", null, "Db");
        _host.Configuration[ScopeOptions.Variable] = "App";

        var relative = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await relative.RunAsync("secret", "list", "--folder", "Sub");
        await Assert.That(relative.Stdout).IsEqualTo("Sub/Key\n");

        var absolute = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await absolute.RunAsync("secret", "list", "--folder", "/Other");
        await Assert.That(absolute.Stdout).IsEqualTo("/Other/Db\n");

        var root = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await root.RunAsync("secret", "list", "--folder", "/");
        await Assert.That(root.Stdout).IsEqualTo("/Other/Db\nDb\nSub/Key\n");
    }

    [Test]
    public async Task SecretList_MissingScope_IsFolderNotFound()
    {
        _host.Api.AddFolder("Other", null, "Db");
        _host.Configuration[ScopeOptions.Variable] = "App";

        var exitCode = await _host.RunAsync("secret", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FolderNotFound);
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task FolderList_ScopeUnderUnreadableParent_ListsTheAccessibleFolders()
    {
        // the client can read App/Backend, App itself only as its parent
        var app = _host.Api.AddParentFolder("App");
        var backend = _host.Api.AddFolder("Backend", app);
        _host.Api.AddFolder("Deep", backend);
        _host.Configuration[ScopeOptions.Variable] = "App";

        var exitCode = await _host.RunAsync("folder", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Backend\nBackend/Deep\n");
    }

    [Test]
    public async Task SecretList_ScopeUnderUnreadableParent_ListsItsSecrets()
    {
        var app = _host.Api.AddParentFolder("App");
        _host.Api.AddFolder("Backend", app, "Db");
        _host.Configuration[ScopeOptions.Variable] = "App/Backend";

        var exitCode = await _host.RunAsync("secret", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Db\n");
    }

    [Test]
    public async Task SecretList_ScopeIsUnreadableParent_ListsTheAccessibleSubfolders()
    {
        var app = _host.Api.AddParentFolder("App");
        _host.Api.AddFolder("Backend", app, "Db");
        _host.Configuration[ScopeOptions.Variable] = "App";

        var exitCode = await _host.RunAsync("secret", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Backend/Db\n");
    }

    [Test]
    public async Task SecretList_FolderIsUnreadableParent_IsPermissionDenied()
    {
        var app = _host.Api.AddParentFolder("App");
        _host.Api.AddFolder("Backend", app, "Db");

        var exitCode = await _host.RunAsync("secret", "list", "--folder", "App");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.PermissionDenied);
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task TransformList_IsScoped_Relative()
    {
        _host.Api.Transforms["App/settings"] = new ExecuteTransformResponse(true, "");
        _host.Api.Transforms["App/Sub/web.config"] = new ExecuteTransformResponse(true, "");
        _host.Api.Transforms["Other/settings"] = new ExecuteTransformResponse(true, "");
        _host.Configuration[ScopeOptions.Variable] = "App";

        var scoped = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await scoped.RunAsync("transform", "list");
        await Assert.That(scoped.Stdout).IsEqualTo("settings\nSub/web.config\n");

        var sub = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await sub.RunAsync("transform", "list", "--folder", "Sub");
        await Assert.That(sub.Stdout).IsEqualTo("Sub/web.config\n");

        var absolute = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await absolute.RunAsync("transform", "list", "--folder", "/Other");
        await Assert.That(absolute.Stdout).IsEqualTo("/Other/settings\n");
    }

    private Task WriteManifestAsync(string json) =>
        File.WriteAllTextAsync(_host.PathIn(ProjectManifest.FileName), json, new UTF8Encoding(false));
}
