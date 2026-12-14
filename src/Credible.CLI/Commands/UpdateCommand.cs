using System.Runtime.InteropServices;
using Credible.CLI.Update;

namespace Credible.CLI.Commands;

/// <summary>
/// Updates the CLI to the latest release, or to the release of <c>--version</c>, from the same releases as the install
/// scripts (<see cref="IReleaseSource"/>): downloads the archive for this platform, checks it against the release's
/// <c>checksums.txt</c> and replaces the executable (<see cref="ExecutableReplacer"/>). With <c>--check</c> it only
/// tells whether a newer release exists.
/// </summary>
public sealed class UpdateCommand : Command
{
    public static readonly Option<bool> CheckOption = new("--check")
    {
        Description =
            $"Only check for a newer version: exit code {Globals.ExitCodes.Success} when up to date, "
            + $"{Globals.ExitCodes.UpdateAvailable} when one is available",
    };

    public static readonly Option<string?> VersionOption = new("--version")
    {
        Description = "The version to install, also an older one; default: the latest release",
        HelpName = "X.Y.Z",
    };

    public UpdateCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Update, "Updates the CLI to the latest release, or checks for one with --check")
    {
        Add(CheckOption);
        Add(VersionOption);
        SetAction(serviceProvider.GetCommandAction<UpdateAction>());
    }

    public sealed class UpdateAction : CliCommandAction
    {
        private readonly ICliEnvironment _environment;
        private readonly IInstallation _installation;
        private readonly ILogger<UpdateAction> _logger;
        private readonly IReleaseSource _releases;

        public UpdateAction(
            IReleaseSource releases,
            IInstallation installation,
            ICliEnvironment environment,
            ILogger<UpdateAction> logger
        )
            : base(logger)
        {
            _releases = releases;
            _installation = installation;
            _environment = environment;
            _logger = logger;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var check = parseResult.GetValue(CheckOption);
            var versionText = parseResult.GetValue(VersionOption);
            var current = _installation.Version;

            CliVersion? requested = null;
            if (versionText != null && !CliVersion.TryParse(versionText, out requested))
            {
                throw new CliException(
                    Globals.ExitCodes.InvalidArgument,
                    logMessage: true,
                    $"The version '{versionText}' is invalid: use X.Y.Z, e.g. 1.2.0."
                );
            }

            if (check && requested != null)
            {
                throw new CliException(
                    Globals.ExitCodes.InvalidArgument,
                    logMessage: true,
                    "--check and --version can't be combined."
                );
            }

            if (check)
            {
                var latest = await _releases.GetLatestVersionAsync(ct);
                if (latest > current)
                {
                    _logger.LogInformation(
                        "credible {latest} is available (installed: {current}). Run `credible {command}` to install it.",
                        latest,
                        current,
                        Globals.Commands.Update
                    );
                    return Globals.ExitCodes.UpdateAvailable;
                }

                _logger.LogInformation("credible {current} is up to date (latest: {latest}).", current, latest);
                return Globals.ExitCodes.Success;
            }

            var path = _installation.ExecutablePath
                ?? throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    "This CLI doesn't run as its own executable (credible), so it can't update itself: install it "
                        + "with the install script."
                );
            var runtime = _installation.RuntimeIdentifier
                ?? throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    $"There are no releases of the CLI for this platform ({RuntimeInformation.OSDescription}, "
                        + $"{RuntimeInformation.ProcessArchitecture}): they're published for Linux and macOS (x64, arm64) "
                        + "and Windows (x64), and as the Docker image loreggia/credible-cli."
                );

            ExecutableReplacer.DeleteReplaced(path);

            var target = requested;
            if (target == null)
            {
                target = await _releases.GetLatestVersionAsync(ct);
                if (target <= current)
                {
                    _logger.LogInformation("credible {current} is up to date (latest: {latest}).", current, target);
                    return Globals.ExitCodes.Success;
                }
            }
            else if (target.Equals(current))
            {
                _logger.LogInformation("credible {current} is already installed.", current);
                return Globals.ExitCodes.Success;
            }

            // before the download, which is for nothing when the executable can't be replaced
            var container = UpdateEnvironment.IsContainerImage(_environment);
            var hint =
                container ? "In the Docker image, pull a newer tag of loreggia/credible-cli instead."
                : OperatingSystem.IsWindows()
                    ? "Run it in a terminal as administrator, or reinstall with the install script."
                : "Run it with sudo, or reinstall with the install script.";
            ExecutableReplacer.EnsureWritable(path, hint);

            if (container)
            {
                _logger.LogWarning(
                    "This updates the CLI in this container only: it's lost when the container is recreated. Pull a "
                        + "newer tag of the image loreggia/credible-cli instead."
                );
            }

            var archiveName = ReleaseArchive.GetFileName(runtime);
            _logger.LogInformation("Downloading credible {version} ({archive})...", target, archiveName);
            var archive = await _releases.DownloadAsync(target, archiveName, ct);
            var checksums = await _releases.DownloadAsync(target, ReleaseArchive.ChecksumsFileName, ct);
            ReleaseArchive.VerifyChecksum(archive, archiveName, checksums);
            var executable = ReleaseArchive.ExtractExecutable(archive, runtime);

            ExecutableReplacer.Replace(path, executable, hint);

            _logger.LogInformation("Updated credible {current} to {version} ({path}).", current, target, path);
            return Globals.ExitCodes.Success;
        }
    }
}
