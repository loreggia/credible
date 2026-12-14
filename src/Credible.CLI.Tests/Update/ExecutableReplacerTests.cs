using System.Runtime.Versioning;
using Credible.CLI.Update;

namespace Credible.CLI.Tests.Update;

public sealed class ExecutableReplacerTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("credible-replacer-tests").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Test]
    public async Task Replace_WritesTheNewExecutable_AndLeavesNoTemporaryFile()
    {
        var path = Path.Combine(_directory, "credible");
        await File.WriteAllTextAsync(path, "old");

        ExecutableReplacer.Replace(path, "new"u8.ToArray(), "hint");

        await Assert.That(await File.ReadAllTextAsync(path)).IsEqualTo("new");
        var others = Directory
            .GetFiles(_directory)
            .Select(Path.GetFileName)
            .Where(f => f != "credible" && f != "credible" + ExecutableReplacer.ReplacedSuffix);
        await Assert.That(others).IsEmpty();
    }

    [Test]
    [ExcludeOn(TUnit.Core.Enums.OS.Windows)]
    [UnsupportedOSPlatform("windows")]
    public async Task Replace_MakesTheExecutableExecutable()
    {
        var path = Path.Combine(_directory, "credible");
        await File.WriteAllTextAsync(path, "old");

        ExecutableReplacer.Replace(path, "new"u8.ToArray(), "hint");

        // 755 whatever the umask
        await Assert.That(File.GetUnixFileMode(path)).IsEqualTo((UnixFileMode)Convert.ToInt32("755", 8));
    }

    [Test]
    [RunOn(TUnit.Core.Enums.OS.Windows)]
    public async Task Replace_OnWindows_KeepsTheOldExecutableUntilItsDeleted()
    {
        var path = Path.Combine(_directory, "credible.exe");
        await File.WriteAllTextAsync(path, "old");

        ExecutableReplacer.Replace(path, "new"u8.ToArray(), "hint");

        await Assert.That(await File.ReadAllTextAsync(path + ExecutableReplacer.ReplacedSuffix)).IsEqualTo("old");

        ExecutableReplacer.DeleteReplaced(path);

        await Assert.That(File.Exists(path + ExecutableReplacer.ReplacedSuffix)).IsFalse();
    }

    [Test]
    public async Task Replace_InADirectoryThatDoesNotExist_FailsWithAHint()
    {
        var path = Path.Combine(_directory, "missing", "credible");

        var exception = Assert.Throws<CliException>(() => ExecutableReplacer.Replace(path, "new"u8.ToArray(), "hint"));

        await Assert.That(exception.ExitCode).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(exception.Message).Contains("hint");
    }

    [Test]
    [RunOn(TUnit.Core.Enums.OS.Windows)]
    public async Task Replace_OnWindows_WhileAnEarlierExecutableStillRuns_KeepsBothUntilTheyEnd()
    {
        var path = Path.Combine(_directory, "credible.exe");
        await File.WriteAllTextAsync(path, "old");
        await File.WriteAllTextAsync(path + ExecutableReplacer.ReplacedSuffix, "older");

        // like a running executable: it can't be deleted
        using (new FileStream(path + ExecutableReplacer.ReplacedSuffix, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            ExecutableReplacer.Replace(path, "new"u8.ToArray(), "hint");

            await Assert.That(await File.ReadAllTextAsync(path)).IsEqualTo("new");
            await Assert.That(Directory.GetFiles(_directory, "credible.exe.*.old")).Count().IsEqualTo(1);
        }

        ExecutableReplacer.DeleteReplaced(path);

        await Assert.That(Directory.GetFiles(_directory)).IsEquivalentTo([path]);
    }

    [Test]
    [ExcludeOn(TUnit.Core.Enums.OS.Windows)]
    public async Task DeleteReplaced_OutsideWindows_DeletesNothing()
    {
        var path = Path.Combine(_directory, "credible");
        await File.WriteAllTextAsync(path + ExecutableReplacer.ReplacedSuffix, "someone's file");

        ExecutableReplacer.DeleteReplaced(path);

        await Assert.That(File.Exists(path + ExecutableReplacer.ReplacedSuffix)).IsTrue();
    }

    [Test]
    public async Task EnsureWritable_InADirectoryThatDoesNotExist_FailsWithTheHint()
    {
        var path = Path.Combine(_directory, "missing", "credible");

        var exception = Assert.Throws<CliException>(() => ExecutableReplacer.EnsureWritable(path, "the hint"));

        await Assert.That(exception.Message).EndsWith("the hint");
    }

    [Test]
    public async Task EnsureWritable_LeavesNothingBehind()
    {
        var path = Path.Combine(_directory, "credible");

        ExecutableReplacer.EnsureWritable(path, "hint");

        await Assert.That(Directory.GetFiles(_directory)).IsEmpty();
    }
}
