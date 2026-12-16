using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// The <c>secret</c> subcommands that change a secret other than its value: delete, revoke, unrevoke, rename and
/// move. They find the secret by its path (<see cref="SecretLookup"/>) and write nothing on success.
/// </summary>
public static class SecretChangeCommands
{
    public static readonly Option<string> ReasonOption = new("--reason")
    {
        Description = "Why the value is revoked, shown with it",
    };

    public static readonly Argument<string> NameArgument = new("name") { Description = "The secret's new name" };

    public static readonly Argument<string> FolderArgument = new("folder")
    {
        Description = "The folder to move the secret to, e.g. 'Apps/Web'",
    };

    public static Command Delete(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.Delete, "Deletes a secret with all its values and versions")
        {
            GetSecretCommand.SecretOption,
            Confirmation.YesOption,
        };
        command.SetAction(serviceProvider.GetCommandAction<DeleteSecretAction>());
        return command;
    }

    public static Command Revoke(IServiceProvider serviceProvider)
    {
        var command = new Command(
            Globals.Commands.Revoke,
            "Revokes a secret's current value (the environment's override with -e), e.g. because it leaked"
        )
        {
            GetSecretCommand.SecretOption,
            ReasonOption,
        };
        command.SetAction(serviceProvider.GetCommandAction<RevokeSecretAction>());
        return command;
    }

    public static Command Unrevoke(IServiceProvider serviceProvider)
    {
        var command = new Command(
            Globals.Commands.Unrevoke,
            "Undoes the revocation of a secret's value (the environment's override with -e)"
        )
        {
            GetSecretCommand.SecretOption,
        };
        command.SetAction(serviceProvider.GetCommandAction<UnrevokeSecretAction>());
        return command;
    }

    public static Command Rename(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.Rename, "Renames a secret")
        {
            GetSecretCommand.SecretOption,
            NameArgument,
        };
        command.SetAction(serviceProvider.GetCommandAction<RenameSecretAction>());
        return command;
    }

    public static Command Move(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.Move, "Moves a secret to another folder")
        {
            GetSecretCommand.SecretOption,
            FolderArgument,
        };
        command.SetAction(serviceProvider.GetCommandAction<MoveSecretAction>());
        return command;
    }

    /// <summary>
    /// The base of the actions: resolves <c>--secret</c> with the scope and finds the secret.
    /// </summary>
    public abstract class SecretChangeAction : CliCommandAction
    {
        protected SecretChangeAction(IApiClient apiClient, IOptions<ScopeOptions> scope, ILogger logger)
            : base(logger)
        {
            ApiClient = apiClient;
            Scope = scope;
            Logger = logger;
        }

        protected IApiClient ApiClient { get; }

        protected ILogger Logger { get; }

        protected IOptions<ScopeOptions> Scope { get; }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = Scope.Value.Resolve(parseResult.GetRequiredValue(GetSecretCommand.SecretOption));
            var uid = await SecretLookup.FindAsync(ApiClient, path, ct);
            await ChangeAsync(parseResult, uid, path, ct);
            return Globals.ExitCodes.Success;
        }

        /// <summary>
        /// Makes the change.
        /// </summary>
        /// <param name="parseResult">The command line.</param>
        /// <param name="uid">The secret.</param>
        /// <param name="path">The secret's full path.</param>
        /// <param name="ct">The cancellation token.</param>
        protected abstract Task ChangeAsync(ParseResult parseResult, Guid uid, string path, CancellationToken ct);
    }

    public sealed class DeleteSecretAction : SecretChangeAction
    {
        private readonly ICliEnvironment _environment;

        public DeleteSecretAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<ScopeOptions> scope,
            ILogger<DeleteSecretAction> logger
        )
            : base(apiClient, scope, logger)
        {
            _environment = environment;
        }

        protected override async Task ChangeAsync(ParseResult parseResult, Guid uid, string path, CancellationToken ct)
        {
            Confirmation.Require(
                _environment,
                parseResult,
                $"Delete the secret {path} with all its values and versions?"
            );
            await ApiClient.DeleteSecretAsync(uid, ct);
            Logger.LogInformation("Deleted {path}.", path);
        }
    }

    public sealed class RevokeSecretAction : SecretChangeAction
    {
        private readonly IOptions<EnvironmentOptions> _options;

        public RevokeSecretAction(
            IApiClient apiClient,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<RevokeSecretAction> logger
        )
            : base(apiClient, scope, logger)
        {
            _options = options;
        }

        protected override async Task ChangeAsync(ParseResult parseResult, Guid uid, string path, CancellationToken ct)
        {
            await ApiClient.RevokeSecretAsync(
                new RevokeSecretValueRequest(uid, _options.Value.Name, parseResult.GetValue(ReasonOption)),
                ct
            );
            Logger.LogInformation("Revoked {path}.", path);
        }
    }

    public sealed class UnrevokeSecretAction : SecretChangeAction
    {
        private readonly IOptions<EnvironmentOptions> _options;

        public UnrevokeSecretAction(
            IApiClient apiClient,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<UnrevokeSecretAction> logger
        )
            : base(apiClient, scope, logger)
        {
            _options = options;
        }

        protected override async Task ChangeAsync(ParseResult parseResult, Guid uid, string path, CancellationToken ct)
        {
            await ApiClient.UnrevokeSecretAsync(new UnrevokeSecretValueRequest(uid, _options.Value.Name), ct);
            Logger.LogInformation("Undid the revocation of {path}.", path);
        }
    }

    public sealed class RenameSecretAction : SecretChangeAction
    {
        public RenameSecretAction(
            IApiClient apiClient,
            IOptions<ScopeOptions> scope,
            ILogger<RenameSecretAction> logger
        )
            : base(apiClient, scope, logger) { }

        protected override async Task ChangeAsync(ParseResult parseResult, Guid uid, string path, CancellationToken ct)
        {
            var name = parseResult.GetRequiredValue(NameArgument).Trim();
            await ApiClient.MoveSecretAsync(new MoveSecretRequest(uid, Name: name), ct);
            Logger.LogInformation("Renamed {path} to {name}.", path, name);
        }
    }

    public sealed class MoveSecretAction : SecretChangeAction
    {
        public MoveSecretAction(IApiClient apiClient, IOptions<ScopeOptions> scope, ILogger<MoveSecretAction> logger)
            : base(apiClient, scope, logger) { }

        protected override async Task ChangeAsync(ParseResult parseResult, Guid uid, string path, CancellationToken ct)
        {
            var folderPath = Scope.Value.Resolve(parseResult.GetRequiredValue(FolderArgument));
            var folders = new FolderPaths(await ApiClient.GetFoldersAsync(ct));
            if (folderPath.Length == 0 || folders.Find(folderPath) is not { } folderUid)
            {
                throw new CliException(
                    Globals.ExitCodes.FolderNotFound,
                    true,
                    $"The folder {folderPath} does not exist or can't be read."
                );
            }

            await ApiClient.MoveSecretAsync(new MoveSecretRequest(uid, folderUid), ct);
            Logger.LogInformation("Moved {path} to {folder}.", path, folderPath);
        }
    }
}
