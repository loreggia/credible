using System.Net;
using Credible.CLI.Api;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.Time.Testing;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// The commands that change secrets and folders.
/// </summary>
[NotInParallel(nameof(CommandTests))]
public class WriteCommandTests
{
    private CliTestHost _host = null!;

    [Before(Test)]
    public void SetUp() => _host = new CliTestHost();

    [After(Test)]
    public void TearDown() => _host.Dispose();

    // secret set

    [Test]
    public async Task Set_Value_SendsTheValue_AndWritesNothing()
    {
        var exitCode = await _host.RunAsync("secret", "set", "--secret", "Apps/Db", "--value", "p@ss");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Stdout).IsEmpty();
        var (request, file) = _host.Api.SetRequests.Single();
        await Assert.That(request.Path).IsEqualTo("Apps/Db");
        await Assert.That(request.Value).IsEqualTo("p@ss");
        await Assert.That(request.Environment).IsNull();
        await Assert.That(request.Create).IsTrue();
        await Assert.That(request.CreateFolders).IsFalse();
        await Assert.That(request.Kind).IsNull();
        await Assert.That(request.ExpiresAt).IsNull();
        await Assert.That(file).IsNull();
    }

    [Test]
    [Arguments("p@ss\n", "p@ss")]
    [Arguments("p@ss\r\n", "p@ss")]
    [Arguments("line 1\nline 2\n\n", "line 1\nline 2\n")]
    [Arguments("no newline", "no newline")]
    public async Task Set_Stdin_ReadsTheValue_WithoutOneTrailingLineBreak(string stdin, string expected)
    {
        _host.Environment.Stdin = stdin;

        var exitCode = await _host.RunAsync("secret", "set", "--secret", "Apps/Db", "--stdin");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.SetRequests.Single().Request.Value).IsEqualTo(expected);
    }

    [Test]
    public async Task Set_File_UploadsIt_WithoutAValue()
    {
        var path = Path.Combine(_host.Environment.CurrentDirectory, "cert.pem");
        await File.WriteAllTextAsync(path, "-----BEGIN");

        var exitCode = await _host.RunAsync("secret", "set", "--secret", "Apps/Cert", "--file", path);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var (request, file) = _host.Api.SetRequests.Single();
        await Assert.That(request.Value).IsNull();
        await Assert.That(file!.FileName).IsEqualTo("cert.pem");
        await Assert.That(file.Content).IsEquivalentTo("-----BEGIN"u8.ToArray());
    }

    [Test]
    public async Task Set_MissingFile_IsFileNotFound()
    {
        var exitCode = await _host.RunAsync("secret", "set", "--secret", "Apps/Cert", "--file", "missing.pem");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FileNotFound);
        await Assert.That(_host.Api.SetRequests).IsEmpty();
    }

    [Test]
    [Arguments("--value", "a", "--stdin")]
    [Arguments("--kind", "value", "--stdin", "--file", "a.pem")]
    [Arguments("--kind", "file", "--value", "a")]
    [Arguments("--value", "a", "--kind", "file")]
    [Arguments("--file", "a.pem", "--kind", "value")]
    [Arguments("--value", "a", "--expires", "tomorrow")]
    [Arguments("--value", "a", "--expires", "03/01/2027")]
    [Arguments("--value", "a", "--kind", "bogus")]
    public async Task Set_InvalidOptions_AreRefused(params string[] options)
    {
        var exitCode = await _host.RunAsync(["secret", "set", "--secret", "Apps/Db", .. options]);

        await Assert.That(exitCode).IsNotEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.SetRequests).IsEmpty();
    }

    [Test]
    public async Task Set_NoValueAtAll_IsRefused()
    {
        var exitCode = await _host.RunAsync("secret", "set", "--secret", "Apps/Db");

        await Assert.That(exitCode).IsNotEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.ParseErrors.ToString()).Contains("exactly one of --value, --stdin and --file");
    }

    [Test]
    public async Task Set_Options_AreSent()
    {
        _host.Configuration[ScopeOptions.Variable] = "Apps";

        var exitCode = await _host.RunAsync(
            "secret",
            "set",
            "--secret",
            "Web/Db",
            "--value",
            "x",
            "-e",
            "staging",
            "--kind",
            "value",
            "--no-create",
            "--create-folders"
        );

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var request = _host.Api.SetRequests.Single().Request;
        await Assert.That(request.Path).IsEqualTo("Apps/Web/Db");
        await Assert.That(request.Environment).IsEqualTo("staging");
        await Assert.That(request.Kind).IsEqualTo(SecretKind.Value);
        await Assert.That(request.Create).IsFalse();
        await Assert.That(request.CreateFolders).IsTrue();
    }

    [Test]
    [Arguments("2027-03-01", "2027-03-01T00:00:00+00:00")]
    [Arguments("2027-03-01T12:30:00Z", "2027-03-01T12:30:00+00:00")]
    [Arguments("2027-03-01T12:30:00+02:00", "2027-03-01T10:30:00+00:00")]
    [Arguments("90d", "2026-04-01T08:00:00+00:00")]
    [Arguments("12h", "2026-01-01T20:00:00+00:00")]
    [Arguments("30m", "2026-01-01T08:30:00+00:00")]
    public async Task Set_Expires_IsADateOrADurationFromNow(string expires, string expected)
    {
        _host.TimeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero));

        var exitCode = await _host.RunAsync(
            "secret",
            "set",
            "--secret",
            "Apps/Db",
            "--value",
            "x",
            "--expires",
            expires
        );

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert
            .That(_host.Api.SetRequests.Single().Request.ExpiresAt)
            .IsEqualTo(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task Set_Verbose_LogsTheVersion()
    {
        _host.Api.SetResponse = request => new SetSecretValueResponse(Guid.NewGuid(), "Db", 4, false);

        await _host.RunAsync("secret", "set", "--secret", "Apps/Db", "--value", "x", "--verbose");

        await Assert.That(_host.Logs.Entries.Select(e => e.Message)).Contains("Set Apps/Db, version 4.");
    }

    [Test]
    [Arguments(HttpStatusCode.Conflict, "Apps/Db is a file secret.", Globals.ExitCodes.Conflict)]
    [Arguments(HttpStatusCode.NotFound, "The secret Apps/Db does not exist.", Globals.ExitCodes.SecretNotFound)]
    [Arguments(HttpStatusCode.NotFound, "The folder Apps does not exist.", Globals.ExitCodes.FolderNotFound)]
    [Arguments(HttpStatusCode.Forbidden, "This needs Write permission.", Globals.ExitCodes.PermissionDenied)]
    public async Task Set_Errors_MapToExitCodes(HttpStatusCode status, string message, int expected)
    {
        _host.Api.WriteError = new ApiRequestException(status, message);

        var exitCode = await _host.RunAsync("secret", "set", "--secret", "Apps/Db", "--value", "x");

        await Assert.That(exitCode).IsEqualTo(expected);
        await Assert.That(_host.Logs.Errors.Single()).Contains(message);
    }

    [Test]
    public async Task Expires_Parse_RejectsZeroAndOtherFormats()
    {
        await Assert.That(SecretExpires.TryParse("0d", TimeProvider.System, out _)).IsFalse();
        await Assert.That(SecretExpires.TryParse("2027-13-01", TimeProvider.System, out _)).IsFalse();
        await Assert.That(SecretExpires.TryParse("1w", TimeProvider.System, out _)).IsFalse();
        await Assert.That(SecretExpires.TryParse(" 7D ", TimeProvider.System, out _)).IsTrue();
    }

    // secret delete, revoke, unrevoke, rename, move

    [Test]
    public async Task Delete_WithYes_DeletesTheSecretFoundByPath()
    {
        var folder = _host.Api.AddFolder("Apps", null, "Db");
        var uid = _host.Api.FolderSecrets[folder.Uid][0].Uid;

        var exitCode = await _host.RunAsync("secret", "delete", "--secret", "apps/db", "--yes");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.DeletedSecrets).IsEquivalentTo([uid]);
    }

    [Test]
    public async Task Delete_WithoutYes_InAPipeline_IsInvalidArgument()
    {
        _host.Api.AddFolder("Apps", null, "Db");

        var exitCode = await _host.RunAsync("secret", "delete", "--secret", "Apps/Db");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Logs.Errors.Single()).Contains("--yes");
        await Assert.That(_host.Api.DeletedSecrets).IsEmpty();
    }

    [Test]
    [Arguments("y\n", true)]
    [Arguments("YES\n", true)]
    [Arguments("n\n", false)]
    [Arguments("\n", false)]
    public async Task Delete_OnATerminal_AsksFirst(string answer, bool deleted)
    {
        _host.Api.AddFolder("Apps", null, "Db");
        _host.Environment.IsInputRedirected = false;
        _host.Environment.Stdin = answer;

        var exitCode = await _host.RunAsync("secret", "delete", "--secret", "Apps/Db");

        await Assert.That(exitCode == Globals.ExitCodes.Success).IsEqualTo(deleted);
        await Assert.That(_host.Api.DeletedSecrets.Count).IsEqualTo(deleted ? 1 : 0);
    }

    [Test]
    public async Task Delete_MissingSecret_IsSecretNotFound_AndMissingFolderFolderNotFound()
    {
        _host.Api.AddFolder("Apps", null, "Db");

        await Assert
            .That(await _host.RunAsync("secret", "delete", "--secret", "Apps/Other", "--yes"))
            .IsEqualTo(Globals.ExitCodes.SecretNotFound);
        var other = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await Assert
            .That(await other.RunAsync("secret", "delete", "--secret", "Missing/Db", "--yes"))
            .IsEqualTo(Globals.ExitCodes.FolderNotFound);
    }

    [Test]
    public async Task Revoke_And_Unrevoke_SendTheEnvironmentAndReason()
    {
        var folder = _host.Api.AddFolder("Apps", null, "Db");
        var uid = _host.Api.FolderSecrets[folder.Uid][0].Uid;

        await _host.RunAsync("secret", "revoke", "--secret", "Apps/Db", "-e", "prod", "--reason", "leaked");
        var unrevoke = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await unrevoke.RunAsync("secret", "unrevoke", "--secret", "Apps/Db");

        await Assert
            .That(_host.Api.RevokeRequests)
            .IsEquivalentTo([new RevokeSecretValueRequest(uid, "prod", "leaked")]);
        await Assert.That(_host.Api.UnrevokeRequests).IsEquivalentTo([new UnrevokeSecretValueRequest(uid)]);
    }

    [Test]
    public async Task Revoke_AlreadyRevoked_IsAConflict()
    {
        _host.Api.AddFolder("Apps", null, "Db");
        _host.Api.WriteError = new ApiRequestException(HttpStatusCode.Conflict, "The value is already revoked.");

        var exitCode = await _host.RunAsync("secret", "revoke", "--secret", "Apps/Db");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Conflict);
    }

    [Test]
    public async Task Rename_SendsTheName()
    {
        var folder = _host.Api.AddFolder("Apps", null, "Db");
        var uid = _host.Api.FolderSecrets[folder.Uid][0].Uid;

        var exitCode = await _host.RunAsync("secret", "rename", "--secret", "Apps/Db", "Database");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.MovedSecrets).IsEquivalentTo([new MoveSecretRequest(uid, null, "Database")]);
    }

    [Test]
    public async Task Move_SendsTheFolder_RelativeToTheScope()
    {
        var apps = _host.Api.AddFolder("Apps", null, "Db");
        var web = _host.Api.AddFolder("Web", apps);
        var uid = _host.Api.FolderSecrets[apps.Uid][0].Uid;
        _host.Configuration[ScopeOptions.Variable] = "Apps";

        var exitCode = await _host.RunAsync("secret", "move", "--secret", "Db", "Web");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.MovedSecrets).IsEquivalentTo([new MoveSecretRequest(uid, web.Uid)]);
    }

    [Test]
    public async Task Move_ToAMissingFolder_IsFolderNotFound()
    {
        _host.Api.AddFolder("Apps", null, "Db");

        var exitCode = await _host.RunAsync("secret", "move", "--secret", "Apps/Db", "Other");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FolderNotFound);
        await Assert.That(_host.Api.MovedSecrets).IsEmpty();
    }

    // folder create, delete, rename, move

    [Test]
    public async Task FolderCreate_CreatesTheFolder_UnderItsParent()
    {
        var apps = _host.Api.AddFolder("Apps");

        var exitCode = await _host.RunAsync("folder", "create", "Apps/Web");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var created = _host.Api.CreatedFolders.Single();
        await Assert.That(created.Name).IsEqualTo("Web");
        await Assert.That(created.ParentUid).IsEqualTo(apps.Uid);
    }

    [Test]
    public async Task FolderCreate_MissingParent_NeedsParents()
    {
        var exitCode = await _host.RunAsync("folder", "create", "Apps/Web");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.FolderNotFound);
        await Assert.That(_host.Api.CreatedFolders).IsEmpty();

        var parents = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await Assert.That(await parents.RunAsync("folder", "create", "Apps/Web", "--parents")).IsEqualTo(0);
        await Assert.That(_host.Api.CreatedFolders.Select(f => f.Name)).IsEquivalentTo(["Apps", "Web"]);
        await Assert.That(_host.Api.CreatedFolders[0].ParentUid).IsNull();
        await Assert.That(_host.Api.CreatedFolders[1].ParentUid).IsNotNull();
    }

    [Test]
    public async Task FolderCreate_Existing_IsAConflict_ButNotWithParents()
    {
        _host.Api.AddFolder("Apps");

        await Assert.That(await _host.RunAsync("folder", "create", "apps")).IsEqualTo(Globals.ExitCodes.Conflict);
        var parents = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await Assert.That(await parents.RunAsync("folder", "create", "apps", "-p")).IsEqualTo(0);
        await Assert.That(_host.Api.CreatedFolders).IsEmpty();
    }

    [Test]
    public async Task FolderDelete_Empty_IsDeleted()
    {
        var apps = _host.Api.AddFolder("Apps");

        var exitCode = await _host.RunAsync("folder", "delete", "Apps", "--yes");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Api.DeletedFolders).IsEquivalentTo([apps.Uid]);
    }

    [Test]
    public async Task FolderDelete_NotEmpty_NeedsRecursive()
    {
        var withSecret = _host.Api.AddFolder("A", null, "Db");
        var withFolder = _host.Api.AddFolder("B");
        _host.Api.AddFolder("Sub", withFolder);
        var withTransform = _host.Api.AddFolder("C");
        _host.Api.FolderTransformCounts[withTransform.Uid] = 1;

        foreach (var path in new[] { "A", "B", "C" })
        {
            var host = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
            await Assert
                .That(await host.RunAsync("folder", "delete", path, "--yes"))
                .IsEqualTo(Globals.ExitCodes.Conflict);
        }

        await Assert.That(_host.Api.DeletedFolders).IsEmpty();

        var recursive = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await Assert.That(await recursive.RunAsync("folder", "delete", "A", "-r", "-y")).IsEqualTo(0);
        await Assert.That(_host.Api.DeletedFolders).IsEquivalentTo([withSecret.Uid]);
    }

    [Test]
    public async Task FolderDelete_WithoutYes_InAPipeline_IsInvalidArgument()
    {
        _host.Api.AddFolder("Apps");

        var exitCode = await _host.RunAsync("folder", "delete", "Apps");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Api.DeletedFolders).IsEmpty();
    }

    [Test]
    public async Task FolderRename_KeepsItsPlace()
    {
        var apps = _host.Api.AddFolder("Apps");
        var web = _host.Api.AddFolder("Web", apps);

        var exitCode = await _host.RunAsync("folder", "rename", "Apps/Web", "Frontend");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var update = _host.Api.UpdatedFolders.Single();
        await Assert.That(update.Uid).IsEqualTo(web.Uid);
        await Assert.That(update.Name).IsEqualTo("Frontend");
        await Assert.That(update.ParentUid).IsEqualTo(apps.Uid);
    }

    [Test]
    public async Task FolderMove_IntoAnotherFolder_OrToTheTop()
    {
        var apps = _host.Api.AddFolder("Apps");
        var web = _host.Api.AddFolder("Web", apps);
        var other = _host.Api.AddFolder("Other");

        await Assert.That(await _host.RunAsync("folder", "move", "Apps/Web", "Other")).IsEqualTo(0);
        var top = _host.WithCurrentDirectory(_host.Environment.CurrentDirectory);
        await Assert.That(await top.RunAsync("folder", "move", "Apps/Web", "/")).IsEqualTo(0);

        await Assert.That(_host.Api.UpdatedFolders[0].Uid).IsEqualTo(web.Uid);
        await Assert.That(_host.Api.UpdatedFolders[0].ParentUid).IsEqualTo(other.Uid);
        await Assert.That(_host.Api.UpdatedFolders[0].Name).IsEqualTo("Web");
        await Assert.That(_host.Api.UpdatedFolders[1].ParentUid).IsNull();
        // at the end of the top folders: Apps and Other
        await Assert.That(_host.Api.UpdatedFolders[1].SortOrder).IsEqualTo(2);
    }

    [Test]
    public async Task FolderMove_IntoItself_IsInvalid()
    {
        var apps = _host.Api.AddFolder("Apps");
        _host.Api.AddFolder("Web", apps);

        var exitCode = await _host.RunAsync("folder", "move", "Apps", "Apps/Web");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Api.UpdatedFolders).IsEmpty();
    }
}
