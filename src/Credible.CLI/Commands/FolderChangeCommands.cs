using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Folders;

namespace Credible.CLI.Commands;

/// <summary>
/// The <c>folder</c> subcommands that change folders: create, delete, rename and move. Paths are relative to the
/// scope (<see cref="ScopeOptions"/>) like the others. They write nothing on success.
/// </summary>
public static class FolderChangeCommands
{
    public static readonly Argument<string> PathArgument = new("path") { Description = "The folder, e.g. 'Apps/Web'" };

    public static readonly Argument<string> NameArgument = new("name") { Description = "The folder's new name" };

    public static readonly Argument<string> ParentArgument = new("parent")
    {
        Description = "The folder to move it into, e.g. 'Apps'; '/' for the top level",
    };

    public static readonly Option<bool> ParentsOption = new("--parents", "-p")
    {
        Description = "Also create the parent folders that don't exist, and don't fail if the folder exists",
    };

    public static readonly Option<bool> RecursiveOption = new("--recursive", "-r")
    {
        Description = "Delete a folder that isn't empty, with its subfolders, secrets and transforms",
    };

    public static Command Create(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.Create, "Creates a folder") { PathArgument, ParentsOption };
        command.SetAction(serviceProvider.GetCommandAction<CreateFolderAction>());
        return command;
    }

    public static Command Delete(IServiceProvider serviceProvider)
    {
        var command = new Command(
            Globals.Commands.Delete,
            "Deletes a folder; one that isn't empty only with --recursive"
        )
        {
            PathArgument,
            RecursiveOption,
            Confirmation.YesOption,
        };
        command.SetAction(serviceProvider.GetCommandAction<DeleteFolderAction>());
        return command;
    }

    public static Command Rename(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.Rename, "Renames a folder") { PathArgument, NameArgument };
        command.SetAction(serviceProvider.GetCommandAction<RenameFolderAction>());
        return command;
    }

    public static Command Move(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.Move, "Moves a folder into another one, or to the top level")
        {
            PathArgument,
            ParentArgument,
        };
        command.SetAction(serviceProvider.GetCommandAction<MoveFolderAction>());
        return command;
    }

    /// <summary>
    /// The base of the actions: the folders with their paths.
    /// </summary>
    public abstract class FolderChangeAction : CliCommandAction
    {
        protected FolderChangeAction(IApiClient apiClient, IOptions<ScopeOptions> scope, ILogger logger)
            : base(logger)
        {
            ApiClient = apiClient;
            Scope = scope;
            Logger = logger;
        }

        protected IApiClient ApiClient { get; }

        protected ILogger Logger { get; }

        protected IOptions<ScopeOptions> Scope { get; }

        protected override int NotFoundExitCode => Globals.ExitCodes.FolderNotFound;

        /// <summary>
        /// Finds a folder the client has access to by its full path.
        /// </summary>
        /// <exception cref="CliException">It doesn't exist or can't be read.</exception>
        protected static FolderListItem Find(IReadOnlyList<FolderListItem> folders, FolderPaths paths, string path) =>
            path.Length > 0 && paths.Find(path) is { } uid && paths.IsAccessible(uid)
                ? folders.First(f => f.Uid == uid)
                : throw new CliException(
                    Globals.ExitCodes.FolderNotFound,
                    true,
                    $"The folder {(path.Length == 0 ? "/" : path)} does not exist or can't be read."
                );
    }

    public sealed class CreateFolderAction : FolderChangeAction
    {
        public CreateFolderAction(
            IApiClient apiClient,
            IOptions<ScopeOptions> scope,
            ILogger<CreateFolderAction> logger
        )
            : base(apiClient, scope, logger) { }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = Scope.Value.Resolve(parseResult.GetRequiredValue(PathArgument));
            var names = path.Split('/', StringSplitOptions.TrimEntries);
            if (path.Length == 0 || names.Any(n => n.Length == 0))
            {
                Logger.LogError("'{path}' isn't a folder path, e.g. 'Apps/Web'.", path);
                return Globals.ExitCodes.InvalidArgument;
            }

            var parents = parseResult.GetValue(ParentsOption);
            var paths = new FolderPaths(await ApiClient.GetFoldersAsync(ct));
            if (paths.Find(path) != null)
            {
                if (parents)
                {
                    return Globals.ExitCodes.Success;
                }

                Logger.LogError("The folder {path} already exists.", path);
                return Globals.ExitCodes.Conflict;
            }

            Guid? parentUid = null;
            for (var i = 0; i < names.Length; i++)
            {
                var current = string.Join('/', names[..(i + 1)]);
                if (paths.Find(current) is { } uid)
                {
                    parentUid = uid;
                    continue;
                }

                if (i < names.Length - 1 && !parents)
                {
                    Logger.LogError("The folder {path} does not exist; add --parents to create it too.", current);
                    return Globals.ExitCodes.FolderNotFound;
                }

                parentUid = (
                    await ApiClient.CreateFolderAsync(new CreateFolderRequest(names[i], parentUid, null), ct)
                ).Uid;
                Logger.LogInformation("Created {path}.", current);
            }

            return Globals.ExitCodes.Success;
        }
    }

    public sealed class DeleteFolderAction : FolderChangeAction
    {
        private readonly ICliEnvironment _environment;

        public DeleteFolderAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<ScopeOptions> scope,
            ILogger<DeleteFolderAction> logger
        )
            : base(apiClient, scope, logger)
        {
            _environment = environment;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = Scope.Value.Resolve(parseResult.GetRequiredValue(PathArgument));
            var folders = await ApiClient.GetFoldersAsync(ct);
            var folder = Find(folders, new FolderPaths(folders), path);

            var isEmpty =
                folders.All(f => f.ParentUid != folder.Uid)
                && await ApiClient.CountFolderItemsAsync(folder.Uid, ct) == 0;
            if (!isEmpty && !parseResult.GetValue(RecursiveOption))
            {
                Logger.LogError("The folder {path} isn't empty; add --recursive to delete it with its contents.", path);
                return Globals.ExitCodes.Conflict;
            }

            Confirmation.Require(
                _environment,
                parseResult,
                isEmpty
                    ? $"Delete the folder {path}?"
                    : $"Delete the folder {path} with its subfolders, secrets and transforms?"
            );
            await ApiClient.DeleteFolderAsync(folder.Uid, ct);
            Logger.LogInformation("Deleted {path}.", path);
            return Globals.ExitCodes.Success;
        }
    }

    public sealed class RenameFolderAction : FolderChangeAction
    {
        public RenameFolderAction(
            IApiClient apiClient,
            IOptions<ScopeOptions> scope,
            ILogger<RenameFolderAction> logger
        )
            : base(apiClient, scope, logger) { }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = Scope.Value.Resolve(parseResult.GetRequiredValue(PathArgument));
            var name = parseResult.GetRequiredValue(NameArgument).Trim();
            var folders = await ApiClient.GetFoldersAsync(ct);
            var folder = Find(folders, new FolderPaths(folders), path);

            await ApiClient.UpdateFolderAsync(
                new UpdateFolderRequest(folder.Uid, name, folder.ParentUid, folder.Icon, folder.SortOrder),
                ct
            );
            Logger.LogInformation("Renamed {path} to {name}.", path, name);
            return Globals.ExitCodes.Success;
        }
    }

    public sealed class MoveFolderAction : FolderChangeAction
    {
        public MoveFolderAction(IApiClient apiClient, IOptions<ScopeOptions> scope, ILogger<MoveFolderAction> logger)
            : base(apiClient, scope, logger) { }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = Scope.Value.Resolve(parseResult.GetRequiredValue(PathArgument));
            var parentPath = Scope.Value.Resolve(parseResult.GetRequiredValue(ParentArgument));
            var folders = await ApiClient.GetFoldersAsync(ct);
            var paths = new FolderPaths(folders);
            var folder = Find(folders, paths, path);

            // '/' (or the root through the scope) is the top level
            Guid? parentUid = parentPath.Length == 0 ? null : Find(folders, paths, parentPath).Uid;
            if (
                parentUid is { } uid
                && (
                    uid == folder.Uid
                    || paths
                        .GetPath(uid)
                        .StartsWith(paths.GetPath(folder.Uid) + "/", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                Logger.LogError("A folder can't be moved into itself or one of its subfolders.");
                return Globals.ExitCodes.InvalidArgument;
            }

            // at the end of its new siblings
            var sortOrder = folders.Count(f => f.ParentUid == parentUid && f.Uid != folder.Uid);
            await ApiClient.UpdateFolderAsync(
                new UpdateFolderRequest(folder.Uid, folder.Name, parentUid, folder.Icon, sortOrder),
                ct
            );
            Logger.LogInformation("Moved {path} to {parent}.", path, parentPath.Length == 0 ? "/" : parentPath);
            return Globals.ExitCodes.Success;
        }
    }
}
