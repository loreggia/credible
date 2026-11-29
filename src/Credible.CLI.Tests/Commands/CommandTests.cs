using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Microsoft.Extensions.Logging;
using TUnit.Assertions.Enums;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// Runs each command through the real parsing and services, against a fake API client and environment.
/// </summary>
// the commands share static option instances, so building command trees in parallel would race
[NotInParallel(nameof(CommandTests))]
public class CommandTests
{
    private CliTestHost _host = null!;

    [Before(Test)]
    public void SetUp() => _host = new CliTestHost();

    [After(Test)]
    public void TearDown() => _host.Dispose();

    // secret get

    [Test]
    public async Task Get_Raw_WritesOnlyTheValue()
    {
        _host.Api.AddSecret("Folder/Secret", "p@ss\nword");

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "folder/secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("p@ss\nword");
    }

    [Test]
    public async Task Get_Version_ReadsThatVersion()
    {
        _host.Api.AddSecret("Folder/Secret", "current");
        _host.Api.OldValues[("Folder/Secret", 2)] = "old";

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "--version", "2");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("old");
    }

    [Test]
    public async Task Get_MissingVersion_IsSecretNotFound()
    {
        _host.Api.AddSecret("Folder/Secret", "current");

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "--version", "9");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.SecretNotFound);
    }

    [Test]
    public async Task Versions_WritesOneLinePerVersion_ForTheEnvironment()
    {
        var secret = _host.Api.AddSecret("Folder/Secret", "current");
        _host.Api.Versions[secret.Uid] =
        [
            new SecretVersionListItem(
                2,
                new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero),
                "ci@localhost",
                true
            ),
            new SecretVersionListItem(
                1,
                new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.Zero),
                "admin@localhost",
                false
            ),
        ];

        var exitCode = await _host.RunAsync("secret", "versions", "--secret", "Folder/Secret", "-e", "staging");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert
            .That(_host.Stdout)
            .IsEqualTo(
                "2\t2026-11-28T12:00:00+00:00\tci@localhost\tcurrent\n1\t2026-11-27T09:30:00+00:00\tadmin@localhost\n"
            );
        await Assert.That(_host.Api.VersionEnvironments.Single()).IsEqualTo("staging");
    }

    [Test]
    public async Task Get_Revoked_IsSecretRevoked()
    {
        _host.Api.Error = new ApiRequestException(HttpStatusCode.Gone, "Folder/Secret is revoked.");

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.SecretRevoked);
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task Search_PrintsThePaths_AndWarnsOfMore()
    {
        _host.Api.SearchResponse = new SearchResponse([
            new SearchResultGroup(
                SearchResultType.Secret,
                3,
                [
                    new SearchResult(SearchResultType.Secret, "1", "Db", "Apps/Db", "/secrets"),
                    new SearchResult(SearchResultType.Secret, "2", "Key", "Apps/Key", "/secrets"),
                ]
            ),
            new SearchResultGroup(
                SearchResultType.Transform,
                1,
                [new SearchResult(SearchResultType.Transform, "3", "t", "Apps/t", "/secrets")]
            ),
        ]);

        var exitCode = await _host.RunAsync("search", "is:expiring env:production", "--take", "2");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo(string.Join('\n', "Apps/Db", "Apps/Key", "Apps/t", ""));
        await Assert.That(_host.Api.Searches).IsEquivalentTo([("is:expiring env:production", 2)]);
        await Assert
            .That(_host.Logs.Entries.Any(e => e.Level == LogLevel.Warning && e.Message.StartsWith("1 more")))
            .IsTrue();
    }

    [Test]
    public async Task Search_InvalidQuery_IsAnInvalidArgument_WithoutARequest()
    {
        var exitCode = await _host.RunAsync("search", "color:red");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Api.Searches).IsEmpty();
        await Assert
            .That(_host.Logs.Entries.Any(e => e.Level == LogLevel.Error && e.Message.Contains("color:")))
            .IsTrue();
    }

    [Test]
    public async Task Get_Expiring_WarnsOnStderr_AndWritesTheValue()
    {
        _host.Api.AddSecret("Folder/Secret", "value");
        _host.Api.Expiries["Folder/Secret"] = new SecretExpiry(DateTimeOffset.UtcNow.AddDays(5.5), false, true);

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("value");
        await Assert.That(_host.Logs.Entries).Contains((LogLevel.Warning, "Folder/Secret expires in 6 days."));
    }

    [Test]
    public async Task Get_Expired_FailOnExpired_IsSecretExpired()
    {
        _host.Api.AddSecret("Folder/Secret", "value");
        _host.Api.Expiries["Folder/Secret"] = new SecretExpiry(DateTimeOffset.UtcNow.AddDays(-1), true, false);

        var warned = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");
        var failed = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "--fail-on-expired");

        await Assert.That(warned).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(failed).IsEqualTo(Globals.ExitCodes.SecretExpired);
        await Assert.That(_host.Logs.Errors.Single()).StartsWith("Folder/Secret expired on ");
    }

    [Test]
    public async Task Transform_FailOnExpired_IsSent()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output");
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file, "--fail-on-expired");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.TransformRequests.Single().FailOnExpired).IsTrue();
    }

    [Test]
    public async Task Transform_SkipRevoked_IsSent()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output")
        {
            Warnings = ["Apps/Db is revoked, skipped."],
        };
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file, "--skip-revoked");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.TransformRequests.Single().SkipRevoked).IsTrue();
        await Assert.That(await File.ReadAllTextAsync(file)).IsEqualTo("output");
    }

    [Test]
    public async Task Get_DotEnv_WritesAssignment()
    {
        _host.Api.AddSecret("Folder/Secret", "value");

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "-f", "dotenv", "-var", "X");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("X=\"value\"\n");
    }

    [Test]
    public async Task Get_GitHub_MasksAndAppendsToEnvFile()
    {
        _host.Api.AddSecret("Folder/Secret", "value");
        var envFile = _host.PathIn("github_env");
        await File.WriteAllTextAsync(envFile, "EXISTING=1\n");
        _host.Environment.Variables["GITHUB_ENV"] = envFile;

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "-f", "github", "-var", "X");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("::add-mask::value\n");
        var lines = await File.ReadAllLinesAsync(envFile);
        await Assert.That(lines.Length).IsEqualTo(4);
        await Assert.That(lines[0]).IsEqualTo("EXISTING=1");
        await Assert.That(lines[1]).StartsWith("X<<ghadelimiter_");
        await Assert.That(lines[2]).IsEqualTo("value");
        await Assert.That(lines[3]).IsEqualTo(lines[1]["X<<".Length..]);
    }

    [Test]
    public async Task Get_GitHub_OutsideActions_IsInvalidArgument()
    {
        _host.Api.AddSecret("Folder/Secret", "value");

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "-f", "github", "-var", "X");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task Get_FormatWithoutVariable_IsParseError()
    {
        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "-f", "shell");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.ParseErrors.ToString()).Contains("--variable");
    }

    [Test]
    public async Task Get_MissingSecret_IsSecretNotFound()
    {
        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Missing");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.SecretNotFound);
        await Assert.That(_host.Logs.Errors).Contains("The secret Folder/Missing does not exist.");
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task Get_ConnectionFailure_IsConnectionFailed()
    {
        _host.Api.Error = new HttpRequestException("refused");

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
    }

    // secret get-file

    [Test]
    public async Task GetFile_SavesInCurrentDirectory()
    {
        _host.Api.AddFileSecret("Folder/Secret", "cert.pfx", [1, 2, 3]);

        var exitCode = await _host.RunAsync("secret", "get-file", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert
            .That(await File.ReadAllBytesAsync(_host.PathIn("cert.pfx")))
            .IsEquivalentTo(new byte[] { 1, 2, 3 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetFile_ToStdout()
    {
        _host.Api.AddFileSecret("Folder/Secret", "b.txt", "b"u8.ToArray());

        var exitCode = await _host.RunAsync("secret", "get-file", "--secret", "Folder/Secret", "-o", "-");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("b");
    }

    [Test]
    public async Task GetFile_WithEnvironment_SavesTheEnvironmentsFile()
    {
        _host.Api.AddFileSecret("Folder/Secret", "cert.pfx", [1]);
        _host.Api.FileOverrides[("Folder/Secret", "production")] = ("prod.pfx", [2, 2]);

        var exitCode = await _host.RunAsync("secret", "get-file", "--secret", "Folder/Secret", "-e", "production");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert
            .That(await File.ReadAllBytesAsync(_host.PathIn("prod.pfx")))
            .IsEquivalentTo(new byte[] { 2, 2 }, CollectionOrdering.Matching);
        await Assert.That(_host.Api.DownloadEnvironments).IsEquivalentTo([(string?)"production"]);
    }

    [Test]
    public async Task GetFile_FileOption_IsIgnoredWithAWarning()
    {
        _host.Api.AddFileSecret("Folder/Secret", "cert.pfx", [1]);

        var exitCode = await _host.RunAsync("secret", "get-file", "--secret", "Folder/Secret", "-f", "other.txt");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(File.Exists(_host.PathIn("cert.pfx"))).IsTrue();
        await Assert.That(string.Join(" ", _host.Logs.Entries.Select(e => e.Message))).Contains("--file is deprecated");
    }

    [Test]
    public async Task GetFile_ValueSecret_IsInvalidArgument()
    {
        _host.Api.AddSecret("Folder/Secret", "value");

        var exitCode = await _host.RunAsync("secret", "get-file", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(string.Join(" ", _host.Logs.Entries.Select(e => e.Message))).Contains("use 'secret get'");
        await Assert.That(Directory.GetFiles(_host.Environment.CurrentDirectory)).IsEmpty();
    }

    [Test]
    public async Task Get_FileSecret_IsInvalidArgument()
    {
        _host.Api.AddFileSecret("Folder/Secret", "cert.pfx", [1]);

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert
            .That(string.Join(" ", _host.Logs.Entries.Select(e => e.Message)))
            .Contains("use 'secret get-file'");
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task GetFile_FailedDownload_KeepsExistingFile()
    {
        _host.Api.AddFileSecret("Folder/Secret", "cert.pfx", [1, 2, 3, 4]);
        _host.Api.FailDownloadAfterBytes = 2;
        var target = _host.PathIn("cert.pfx");
        await File.WriteAllTextAsync(target, "old");

        var exitCode = await _host.RunAsync("secret", "get-file", "--secret", "Folder/Secret");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
        await Assert.That(await File.ReadAllTextAsync(target)).IsEqualTo("old");
        await Assert.That(Directory.GetFiles(_host.Environment.CurrentDirectory)).HasSingleItem();
    }

    // environments

    [Test]
    public async Task Get_WithEnvironment_ReadsTheEnvironmentsValue()
    {
        _host.Api.AddSecret("Folder/Secret", "default");
        _host.Api.Overrides[("Folder/Secret", "production")] = "prod";

        var exitCode = await _host.RunAsync("secret", "get", "--secret", "Folder/Secret", "-e", "production");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("prod");
    }

    [Test]
    public async Task Get_WithEnvironmentFromConfiguration_ReadsTheEnvironmentsValue()
    {
        _host.Configuration["CREDIBLE_ENVIRONMENT"] = "production";
        _host.Api.AddSecret("Folder/Secret", "default");
        _host.Api.Overrides[("Folder/Secret", "production")] = "prod";

        await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");

        await Assert.That(_host.Stdout).IsEqualTo("prod");
    }

    [Test]
    public async Task Get_WithoutEnvironment_ReadsTheDefault()
    {
        _host.Api.AddSecret("Folder/Secret", "default");
        _host.Api.Overrides[("Folder/Secret", "production")] = "prod";

        await _host.RunAsync("secret", "get", "--secret", "Folder/Secret");

        await Assert.That(_host.Stdout).IsEqualTo("default");
        await Assert.That(_host.Api.ValueEnvironments).IsEquivalentTo([(string?)null]);
    }

    [Test]
    public async Task SetEnvVar_WithEnvironment_SetsTheEnvironmentsValue()
    {
        _host.Api.AddSecret("Folder/Secret", "default");
        _host.Api.Overrides[("Folder/Secret", "staging")] = "stage";

        await _host.RunAsync("secret", "set-env-var", "--secret", "Folder/Secret", "-var", "X", "-e", "staging");

        await Assert
            .That(_host.Environment.SetVariables)
            .IsEquivalentTo([("X", (string?)"stage", EnvironmentVariableTarget.Process)]);
    }

    [Test]
    public async Task Transform_PassesTheEnvironment()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output");
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        await _host.RunAsync("transform", "-t", "t", "-f", file, "--environment", "staging");

        await Assert.That(_host.Api.TransformRequests.Single().Environment).IsEqualTo("staging");
    }

    // secret set-env-var

    [Test]
    [Arguments(new string[0], EnvironmentVariableTarget.Process)]
    [Arguments(new[] { "--user" }, EnvironmentVariableTarget.User)]
    [Arguments(new[] { "--system" }, EnvironmentVariableTarget.Machine)]
    public async Task SetEnvVar_SetsVariable(string[] targetArgs, EnvironmentVariableTarget target)
    {
        _host.Api.AddSecret("Folder/Secret", "value");

        var exitCode = await _host.RunAsync([
            "secret",
            "set-env-var",
            "--secret",
            "Folder/Secret",
            "-var",
            "X",
            .. targetArgs,
        ]);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Environment.SetVariables).IsEquivalentTo([("X", (string?)"value", target)]);
    }

    [Test]
    public async Task SetEnvVar_MissingSecret_IsSecretNotFound()
    {
        var exitCode = await _host.RunAsync("secret", "set-env-var", "--secret", "Folder/Missing", "-var", "X");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.SecretNotFound);
        await Assert.That(_host.Environment.SetVariables).IsEmpty();
    }

    // transform

    [Test]
    public async Task Transform_InPlace()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output");
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.TransformRequests.Single().Input).IsEqualTo("input");
        await Assert.That(_host.Api.TransformRequests.Single().KeepVariables).IsFalse();
        await Assert.That(await File.ReadAllTextAsync(file, Encoding.UTF8)).IsEqualTo("output");
    }

    [Test]
    public async Task Transform_KeepsEncodingLineEndingsAndTrailingNewLine()
    {
        // the transform (e.g. the JSON handler) returns LF and no trailing newline
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "{\n  \"a\": \"ä\"\n}");
        var file = _host.PathIn("in.json");
        var encoding = new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
        await File.WriteAllTextAsync(file, "{\r\n  \"a\": \"\"\r\n}\r\n", encoding);

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.TransformRequests.Single().Input).IsEqualTo("{\r\n  \"a\": \"\"\r\n}\r\n");
        var expected = encoding.GetPreamble().Concat(encoding.GetBytes("{\r\n  \"a\": \"ä\"\r\n}\r\n"));
        await Assert
            .That(Convert.ToHexString(await File.ReadAllBytesAsync(file)))
            .IsEqualTo(Convert.ToHexString(expected.ToArray()));
    }

    [Test]
    public async Task Transform_WithoutBom_WritesNoBom()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output");
        var file = _host.PathIn("in.txt");
        await File.WriteAllBytesAsync(file, Encoding.UTF8.GetBytes("input"));

        await _host.RunAsync("transform", "-t", "t", "-f", file);

        await Assert
            .That(Convert.ToHexString(await File.ReadAllBytesAsync(file)))
            .IsEqualTo(Convert.ToHexString(Encoding.UTF8.GetBytes("output")));
    }

    [Test]
    public async Task Transform_KeepVariables_IsSent()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output");
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file, "--keep-variables");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.TransformRequests.Single().KeepVariables).IsTrue();
    }

    [Test]
    public async Task Transform_ToOutFile_KeepsInput()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(true, "output");
        var file = _host.PathIn("in.json");
        var outFile = _host.PathIn("out.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file, "-o", outFile);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(await File.ReadAllTextAsync(file)).IsEqualTo("input");
        await Assert.That(await File.ReadAllTextAsync(outFile)).IsEqualTo("output");
    }

    [Test]
    public async Task Transform_Failed_KeepsFile()
    {
        _host.Api.Transforms["t"] = new ExecuteTransformResponse(false, "invalid JSON");
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", file);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.TransformFailed);
        await Assert.That(await File.ReadAllTextAsync(file)).IsEqualTo("input");
        await Assert.That(_host.Logs.Errors).Contains("The transform t failed: invalid JSON");
    }

    [Test]
    public async Task Transform_MissingInputFile_IsFileNotFound()
    {
        var exitCode = await _host.RunAsync("transform", "-t", "t", "-f", _host.PathIn("missing.json"));

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FileNotFound);
        await Assert.That(_host.Api.TransformRequests).IsEmpty();
    }

    [Test]
    public async Task Transform_MissingTransform_IsTransformNotFound()
    {
        var file = _host.PathIn("in.json");
        await File.WriteAllTextAsync(file, "input");

        var exitCode = await _host.RunAsync("transform", "-t", "missing", "-f", file);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.TransformNotFound);
    }

    // test-connection

    [Test]
    public async Task TestConnection_Success()
    {
        await Assert.That(await _host.RunAsync("test-connection")).IsEqualTo(Globals.ExitCodes.Success);
    }

    [Test]
    public async Task TestConnection_FalseResult_IsUnknownError()
    {
        _host.Api.ConnectionResult = false;

        await Assert.That(await _host.RunAsync("tc")).IsEqualTo(Globals.ExitCodes.UnknownError);
    }

    [Test]
    public async Task TestConnection_ConnectionFailure_IsConnectionFailed()
    {
        _host.Api.Error = new HttpRequestException("refused");

        await Assert.That(await _host.RunAsync("tc")).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
    }

    // list

    [Test]
    public async Task FolderList_WritesPaths()
    {
        var root = _host.Api.AddFolder("Root");
        _host.Api.AddFolder("Child", root);

        var exitCode = await _host.RunAsync("folder", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Root\nRoot/Child\n");
    }

    [Test]
    public async Task SecretList_AllFolders_WritesSecretPaths()
    {
        var root = _host.Api.AddFolder("Root", null, "b", "A");
        _host.Api.AddFolder("Child", root, "c");

        var exitCode = await _host.RunAsync("secret", "ls");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Root/A\nRoot/b\nRoot/Child/c\n");
    }

    [Test]
    public async Task SecretList_OneFolder()
    {
        var root = _host.Api.AddFolder("Root", null, "a");
        _host.Api.AddFolder("Child", root, "c");

        var exitCode = await _host.RunAsync("secret", "list", "--folder", "root/child");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Root/Child/c\n");
    }

    [Test]
    public async Task SecretList_UnknownFolder_IsFolderNotFound()
    {
        _host.Api.AddFolder("Root", null, "a");

        var exitCode = await _host.RunAsync("secret", "list", "--folder", "Other");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FolderNotFound);
        await Assert.That(_host.Stdout).IsEmpty();
    }

    [Test]
    public async Task TransformList_WritesPaths()
    {
        _host.Api.Transforms["Web/web.config"] = new ExecuteTransformResponse(true, "");
        _host.Api.Transforms["Apps/appsettings"] = new ExecuteTransformResponse(true, "");

        var exitCode = await _host.RunAsync("transform", "list");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Apps/appsettings\nWeb/web.config\n");
    }

    [Test]
    public async Task TransformList_Folder_OnlyThatFolder()
    {
        _host.Api.Transforms["Web/web.config"] = new ExecuteTransformResponse(true, "");
        _host.Api.Transforms["Apps/appsettings"] = new ExecuteTransformResponse(true, "");

        var exitCode = await _host.RunAsync("transform", "list", "--folder", "Apps");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("Apps/appsettings\n");
    }

    [Test]
    public async Task EnvironmentList_WritesNamesInTheServersOrder()
    {
        _host.Api.Environments.Add(new EnvironmentListItem(Guid.NewGuid(), "staging", null, 1));
        _host.Api.Environments.Add(new EnvironmentListItem(Guid.NewGuid(), "production", null, 2));

        var exitCode = await _host.RunAsync("env", "ls");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEqualTo("staging\nproduction\n");
    }

    // parsing

    [Test]
    public async Task UnknownOption_IsInvalidArgument()
    {
        var exitCode = await _host.RunAsync("tc", "--nope");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.ParseErrors.ToString()).Contains("--nope");
    }

    [Test]
    public async Task Help_IgnoresMissingRequiredOptions()
    {
        var exitCode = await _host.RunAsync("secret", "get", "--help");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.ParseErrors.ToString()).IsEmpty();
    }
}
