using System.Text;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure;
using Credible.CLI.Manifest;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// The commands for a project's secrets: run, export and pull, with the project's credible.json.
/// </summary>
[NotInParallel(nameof(CommandTests))]
public class ProjectCommandTests
{
    private CliTestHost _host = null!;

    [Before(Test)]
    public void SetUp()
    {
        _host = new CliTestHost();
        _host.Api.AddSecret("App/Db", "db password");
        _host.Api.AddSecret("App/ApiKey", "key");
    }

    [After(Test)]
    public void TearDown() => _host.Dispose();

    // manifest

    [Test]
    public async Task Manifest_IsFound_InAParentDirectory()
    {
        await WriteManifestAsync("""{ "env": { "DB": "App/Db" } }""");
        var sub = Directory.CreateDirectory(_host.PathIn("src/app")).FullName;
        var host = _host.WithCurrentDirectory(sub);

        var exitCode = await host.RunAsync("export");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(host.Stdout).IsEqualTo("DB=\"db password\"\n");
    }

    [Test]
    public async Task Manifest_FromTheOptionAndTheVariable()
    {
        var other = Directory.CreateDirectory(_host.PathIn("other")).FullName;
        await File.WriteAllTextAsync(Path.Combine(other, "custom.json"), """{ "env": { "KEY": "App/ApiKey" } }""");
        await WriteManifestAsync("""{ "env": { "DB": "App/Db" } }""");

        await _host.RunAsync("export", "--manifest", "other/custom.json");
        await Assert.That(_host.Stdout).IsEqualTo("KEY=\"key\"\n");

        using var second = new CliTestHost();
        second.Api.AddSecret("App/ApiKey", "key");
        second.Environment.Variables[ManifestProvider.Variable] = Path.Combine(other, "custom.json");
        await second.RunAsync("export");
        await Assert.That(second.Stdout).IsEqualTo("KEY=\"key\"\n");
    }

    [Test]
    [Arguments("""{ "env": { "DB": "App/Db" }, }""", true)]
    [Arguments("""{ "env": { "DB": "App/Db" }, "unknown": 1 }""", false)]
    [Arguments("""{ "env": { "DB": "App/Db" } """, false)]
    [Arguments("""{ "env": { "A=B": "App/Db" } }""", false)]
    [Arguments("""{ "env": { "DB": "" } }""", false)]
    [Arguments("""{ "files": [{ "secret": "App/Cert" }] }""", false)]
    [Arguments("""{ "server": "not a url" }""", false)]
    [Arguments("""{ "environment": "not valid!" }""", false)]
    [Arguments(
        "// a comment, and the schema for editors\n{ \"$schema\": \"x\", \"env\": { \"DB\": \"App/Db\" } }",
        true
    )]
    public async Task Manifest_IsValidated(string json, bool valid)
    {
        await WriteManifestAsync(json);

        var exitCode = await _host.RunAsync("export", "--env", "X=App/ApiKey");

        await Assert.That(exitCode).IsEqualTo(valid ? Globals.ExitCodes.Success : Globals.ExitCodes.InvalidArgument);
        if (!valid)
        {
            await Assert.That(_host.Logs.Errors.Single()).Contains(ProjectManifest.FileName);
        }
    }

    [Test]
    public async Task Manifest_MissingExplicitFile_IsInvalidArgument()
    {
        var exitCode = await _host.RunAsync("export", "--manifest", "missing.json");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task Manifest_ServerAndEnvironment_LoseToTheConfigurationAndOptions()
    {
        await WriteManifestAsync(
            """{ "server": "https://manifest.test", "environment": "dev", "env": { "DB": "App/Db" } }"""
        );
        _host.Api.Overrides[("App/Db", "dev")] = "dev password";
        _host.Api.Overrides[("App/Db", "staging")] = "staging password";
        _host.Api.Overrides[("App/Db", "ci")] = "ci password";

        // the host's configuration (appsettings.json or variables) has a server, but no environment
        var manifestOnly = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await manifestOnly.RunAsync("export");
        await Assert.That(manifestOnly.Stdout).IsEqualTo("DB=\"dev password\"\n");
        await Assert.That(ServerUrl(manifestOnly)).IsEqualTo("https://credible.test");

        // the configuration has the environment variables
        _host.Configuration[EnvironmentOptions.Variable] = "ci";
        var variable = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await variable.RunAsync("export");
        await Assert.That(variable.Stdout).IsEqualTo("DB=\"ci password\"\n");

        var option = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await option.RunAsync("export", "-e", "staging");
        await Assert.That(option.Stdout).IsEqualTo("DB=\"staging password\"\n");
    }

    [Test]
    public async Task Manifest_Server_WinsOverNothing()
    {
        _host.Configuration.Remove("Credible:Server:Url");
        await WriteManifestAsync("""{ "server": "https://manifest.test", "env": { "DB": "App/Db" } }""");

        await _host.RunAsync("export");

        await Assert.That(ServerUrl(_host)).IsEqualTo("https://manifest.test");
    }

    [Test]
    public async Task EnvOption_WinsOverTheManifest()
    {
        await WriteManifestAsync("""{ "env": { "DB": "App/Db", "KEY": "App/ApiKey" } }""");

        await _host.RunAsync("export", "--env", "DB=App/ApiKey", "--env", "EXTRA=App/Db");

        await Assert.That(_host.Stdout).IsEqualTo("DB=\"key\"\nKEY=\"key\"\nEXTRA=\"db password\"\n");
        // one request, each secret once
        await Assert
            .That(_host.Api.ValuesRequests.Single().Secrets.Select(s => s.Path))
            .IsEquivalentTo(["App/ApiKey", "App/Db"]);
    }

    // export

    [Test]
    [Arguments("shell", "export DB='db password'\nexport KEY='key'\n")]
    [Arguments("properties", "DB=db password\nKEY=key\n")]
    [Arguments(
        "azure",
        "##vso[task.setvariable variable=DB;issecret=true]db password\n##vso[task.setvariable variable=KEY;issecret=true]key\n"
    )]
    [Arguments(
        "teamcity",
        "##teamcity[setParameter name='env.DB' value='db password']\n##teamcity[setParameter name='env.KEY' value='key']\n"
    )]
    [Arguments("json", "{\n  \"DB\": \"db password\",\n  \"KEY\": \"key\"\n}\n")]
    public async Task Export_Formats(string format, string expected)
    {
        await WriteManifestAsync("""{ "env": { "DB": "App/Db", "KEY": "App/ApiKey" } }""");

        var exitCode = await _host.RunAsync("export", "--format", format);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout.Replace("\r\n", "\n")).IsEqualTo(expected);
    }

    [Test]
    public async Task Export_Out_WritesTheFile_OnlyForTheUser()
    {
        await WriteManifestAsync("""{ "env": { "DB": "App/Db" } }""");

        var exitCode = await _host.RunAsync("export", "--out", ".env");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEmpty();
        await Assert.That(await File.ReadAllTextAsync(_host.PathIn(".env"))).IsEqualTo("DB=\"db password\"\n");
        if (!OperatingSystem.IsWindows())
        {
            await Assert
                .That(File.GetUnixFileMode(_host.PathIn(".env")))
                .IsEqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Test]
    public async Task Export_GitHub_MasksAndAddsToTheJobEnvironment()
    {
        var gitHubEnv = _host.PathIn("github_env");
        _host.Environment.Variables["GITHUB_ENV"] = gitHubEnv;

        var exitCode = await _host.RunAsync(
            "export",
            "--format",
            "github",
            "--env",
            "DB=App/Db",
            "--env",
            "KEY=App/ApiKey"
        );

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("::add-mask::db password\n::add-mask::key\n");
        var lines = (await File.ReadAllTextAsync(gitHubEnv)).Split('\n');
        await Assert.That(lines[0]).StartsWith("DB<<ghadelimiter_");
        await Assert.That(lines[1]).IsEqualTo("db password");
        await Assert.That(lines[3]).StartsWith("KEY<<ghadelimiter_");
    }

    [Test]
    [Arguments("github", "--out", "x")]
    [Arguments("dotenv", "--user-secrets-id", "x")]
    public async Task Export_OptionsOfOtherFormats_AreParseErrors(string format, string option, string value)
    {
        var exitCode = await _host.RunAsync("export", "--format", format, option, value, "--env", "DB=App/Db");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Api.ValuesRequests).IsEmpty();
    }

    [Test]
    public async Task Export_NamesThatArentShellNames_AreRefusedForShellFormats()
    {
        var exitCode = await _host.RunAsync("export", "--env", "spring.datasource.password=App/Db");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Api.ValuesRequests).IsEmpty();

        // fine for a file format
        var properties = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        exitCode = await properties.RunAsync(
            "export",
            "-f",
            "properties",
            "--env",
            "spring.datasource.password=App/Db"
        );
        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(properties.Stdout).IsEqualTo("spring.datasource.password=db password\n");
    }

    [Test]
    [Arguments("App/Missing", Globals.ExitCodes.SecretNotFound)]
    [Arguments("App/Revoked", Globals.ExitCodes.SecretRevoked)]
    [Arguments("App/Cert", Globals.ExitCodes.InvalidArgument)]
    public async Task Export_SecretsThatCantBeRead_WriteNothing(string path, int expected)
    {
        _host.Api.AddSecret("App/Revoked", "old");
        _host.Api.Revoked.Add("App/Revoked");
        _host.Api.AddFileSecret("App/Cert", "cert.pfx", [1, 2]);

        var exitCode = await _host.RunAsync("export", "--env", "DB=App/Db", "--env", $"X={path}");

        await Assert.That(exitCode).IsEqualTo(expected);
        await Assert.That(_host.Stdout).IsEmpty();
        await Assert.That(_host.Logs.Errors.Single()).Contains("(X)");
    }

    [Test]
    public async Task Export_ExpiredValue_FailsWithFailOnExpired()
    {
        _host.Api.Expiries["App/Db"] = new SecretExpiry(DateTimeOffset.UtcNow.AddDays(-1), true, false);

        var warned = await _host.RunAsync("export", "--env", "DB=App/Db");
        var failed = await _host.RunAsync("export", "--env", "DB=App/Db", "--fail-on-expired");

        await Assert.That(warned).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(failed).IsEqualTo(Globals.ExitCodes.SecretExpired);
    }

    [Test]
    public async Task Export_Nothing_IsInvalidArgument()
    {
        var exitCode = await _host.RunAsync("export");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task Export_DotNetUserSecrets_MergesIntoTheProjectsSecrets()
    {
        await File.WriteAllTextAsync(
            _host.PathIn("App.csproj"),
            """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><UserSecretsId>app-1234</UserSecretsId></PropertyGroup></Project>"""
        );
        var home = Directory.CreateDirectory(_host.PathIn("home")).FullName;
        _host.Environment.Variables["APPDATA"] = home;
        _host.Environment.Variables["HOME"] = home;
        var secretsPath = OperatingSystem.IsWindows()
            ? Path.Combine(home, "Microsoft", "UserSecrets", "app-1234", "secrets.json")
            : Path.Combine(home, ".microsoft", "usersecrets", "app-1234", "secrets.json");
        Directory.CreateDirectory(Path.GetDirectoryName(secretsPath)!);
        await File.WriteAllTextAsync(secretsPath, """{ "Other": "kept", "ConnectionStrings:Db": "old" }""");

        var exitCode = await _host.RunAsync(
            "export",
            "-f",
            "dotnet-user-secrets",
            "--env",
            "ConnectionStrings__Db=App/Db",
            "--env",
            "ApiKey=App/ApiKey"
        );

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var secrets = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(secretsPath))!.AsObject();
        await Assert.That(secrets["Other"]!.GetValue<string>()).IsEqualTo("kept");
        await Assert.That(secrets["ConnectionStrings:Db"]!.GetValue<string>()).IsEqualTo("db password");
        await Assert.That(secrets["ApiKey"]!.GetValue<string>()).IsEqualTo("key");
    }

    [Test]
    public async Task Export_DotNetUserSecrets_WithoutAnId_IsInvalidArgument()
    {
        var exitCode = await _host.RunAsync("export", "-f", "dotnet-user-secrets", "--env", "Db=App/Db");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Logs.Errors.Single()).Contains("--user-secrets-id");
    }

    // run

    [Test]
    public async Task Run_PassesTheSecretsAndReturnsTheExitCode()
    {
        await WriteManifestAsync("""{ "env": { "DB": "App/Db" } }""");
        _host.Processes.ExitCode = 42;

        var exitCode = await _host.RunAsync("run", "--env", "KEY=App/ApiKey", "--", "dotnet", "run", "--no-build");

        await Assert.That(exitCode).IsEqualTo(42);
        var run = _host.Processes.Runs.Single();
        await Assert.That(run.Command).IsEquivalentTo(["dotnet", "run", "--no-build"]);
        await Assert.That(run.Environment["DB"]).IsEqualTo("db password");
        await Assert.That(run.Environment["KEY"]).IsEqualTo("key");
        await Assert.That(run.Directory).IsEqualTo(_host.Environment.CurrentDirectory);
    }

    [Test]
    public async Task Run_SecretThatCantBeRead_DoesntStartTheCommand()
    {
        var exitCode = await _host.RunAsync("run", "--env", "X=App/Missing", "--", "dotnet", "run");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.SecretNotFound);
        await Assert.That(_host.Processes.Runs).IsEmpty();
    }

    [Test]
    public async Task Run_WithoutCommand_IsAParseError()
    {
        var exitCode = await _host.RunAsync("run", "--env", "X=App/Db");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task ProcessRunner_StartsTheCommand_WithTheVariables()
    {
        var runner = new ProcessRunner(NullLogger<ProcessRunner>.Instance);
        string[] command = OperatingSystem.IsWindows()
            ? ["cmd", "/c", "exit %CREDIBLE_TEST_CODE%"]
            : ["sh", "-c", "exit \"$CREDIBLE_TEST_CODE\""];

        var exitCode = await runner.RunAsync(
            command,
            new Dictionary<string, string> { ["CREDIBLE_TEST_CODE"] = "7" },
            _host.Environment.CurrentDirectory
        );

        await Assert.That(exitCode).IsEqualTo(7);
    }

    [Test]
    [ExcludeOn(TUnit.Core.Enums.OS.Windows)]
    public async Task ProcessRunner_StartsTheCommand_WithTheDefaultSigPipeHandling()
    {
        var runner = new ProcessRunner(NullLogger<ProcessRunner>.Instance);

        // with SIGPIPE ignored (as the .NET runtime has it), the shell would survive and exit with 0
        var exitCode = await runner.RunAsync(
            ["sh", "-c", "kill -PIPE $$; exit 0"],
            new Dictionary<string, string>(),
            _host.Environment.CurrentDirectory
        );

        await Assert.That(exitCode).IsEqualTo(128 + 13);
    }

    [Test]
    public async Task ProcessRunner_MissingCommand_IsCommandNotStarted()
    {
        var runner = new ProcessRunner(NullLogger<ProcessRunner>.Instance);

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            runner.RunAsync(
                ["credible-test-missing-command"],
                new Dictionary<string, string>(),
                _host.Environment.CurrentDirectory
            )
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.CommandNotStarted);
    }

    // pull

    [Test]
    public async Task Pull_WritesTheFilesAndRunsTheTransforms_RelativeToTheManifest()
    {
        _host.Api.AddFileSecret("App/Cert", "cert.pfx", [1, 2, 3]);
        _host.Api.Transforms["App/settings"] = new ExecuteTransformResponse(true, "{ \"Db\": \"secret\" }");
        await WriteManifestAsync(
            """
            {
              "files": [{ "secret": "App/Cert", "path": "certs/app.pfx" }],
              "transforms": [{ "transform": "App/settings", "file": "appsettings.Local.json", "source": "appsettings.json" }]
            }
            """
        );
        await File.WriteAllTextAsync(_host.PathIn("appsettings.json"), "{ \"Db\": \"${secret:Db}\" }");
        var host = _host.WithCurrentDirectory(Directory.CreateDirectory(_host.PathIn("sub")).FullName);

        var exitCode = await host.RunAsync("pull", "-e", "dev");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert
            .That(await File.ReadAllBytesAsync(_host.PathIn("certs/app.pfx")))
            .IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert
            .That(await File.ReadAllTextAsync(_host.PathIn("appsettings.Local.json")))
            .IsEqualTo("{ \"Db\": \"secret\" }");
        var request = host.Api.TransformRequests.Single();
        await Assert.That(request.Input).IsEqualTo("{ \"Db\": \"${secret:Db}\" }");
        await Assert.That(request.Environment).IsEqualTo("dev");
    }

    [Test]
    public async Task Pull_DryRun_WritesNothing()
    {
        _host.Api.AddFileSecret("App/Cert", "cert.pfx", [1]);
        _host.Api.Transforms["App/settings"] = new ExecuteTransformResponse(true, "x");
        await WriteManifestAsync(
            """{ "files": [{ "secret": "App/Cert", "path": "c.pfx" }], "transforms": [{ "transform": "App/settings", "file": "a.json" }] }"""
        );

        var exitCode = await _host.RunAsync("pull", "--dry-run");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(File.Exists(_host.PathIn("c.pfx"))).IsFalse();
        await Assert.That(_host.Api.TransformRequests).IsEmpty();
        await Assert.That(_host.Api.DownloadEnvironments).IsEmpty();
    }

    [Test]
    public async Task Pull_WithoutManifest_IsInvalidArgument()
    {
        var exitCode = await _host.RunAsync("pull");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task Pull_ValueSecretAsFile_IsInvalidArgument()
    {
        await WriteManifestAsync("""{ "files": [{ "secret": "App/Db", "path": "db.txt" }] }""");

        var exitCode = await _host.RunAsync("pull");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(File.Exists(_host.PathIn("db.txt"))).IsFalse();
    }

    [Test]
    public async Task Pull_MissingTransform_IsTransformNotFound()
    {
        await File.WriteAllTextAsync(_host.PathIn("a.json"), "{}");
        await WriteManifestAsync("""{ "transforms": [{ "transform": "App/missing", "file": "a.json" }] }""");

        var exitCode = await _host.RunAsync("pull");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.TransformNotFound);
    }

    private Task WriteManifestAsync(string json) =>
        File.WriteAllTextAsync(_host.PathIn(ProjectManifest.FileName), json, new UTF8Encoding(false));

    private static string ServerUrl(CliTestHost host) =>
        host.Services!.GetRequiredService<IOptions<ServerOptions>>().Value.Url.TrimEnd('/');
}
