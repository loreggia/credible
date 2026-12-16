using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;

namespace Credible.CLI.Commands;

/// <summary>
/// The <c>list</c> subcommands. They write one path or name per line to stdout, sorted, so the output can be used
/// in scripts and passed to other commands (e.g. <c>secret get --secret</c>). With a scope (<see cref="ScopeOptions"/>)
/// they list what's in the scope's folder, with paths relative to it.
/// </summary>
public static class ListCommands
{
    public static readonly Option<string> FolderOption = new("--folder")
    {
        Description =
            "Only list the secrets of this folder, e.g. 'Parent/Child' [default: all readable folders, or the scope's folder and its subfolders]",
    };

    public static readonly Option<string> TransformFolderOption = new("--folder")
    {
        Description =
            "Only list the transforms in this folder and its subfolders, e.g. 'Parent/Child' [default: all readable folders, or the scope's folder]",
    };

    public static Command Environments(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.List, "Lists the environments, in their sort order");
        command.Aliases.Add(Globals.Commands.ListAlias);
        command.SetAction(serviceProvider.GetCommandAction<ListEnvironmentsAction>());
        return command;
    }

    public static Command Folders(IServiceProvider serviceProvider)
    {
        var command = new Command(Globals.Commands.List, "Lists the folders the client can read");
        command.Aliases.Add(Globals.Commands.ListAlias);
        command.SetAction(serviceProvider.GetCommandAction<ListFoldersAction>());
        return command;
    }

    public static Command Secrets(IServiceProvider serviceProvider)
    {
        var command = new Command(
            Globals.Commands.List,
            "Lists the secrets the client can read, as '<folder>/<secret>'"
        )
        {
            FolderOption,
        };
        command.Aliases.Add(Globals.Commands.ListAlias);
        command.SetAction(serviceProvider.GetCommandAction<ListSecretsAction>());
        return command;
    }

    public static Command Transforms(IServiceProvider serviceProvider)
    {
        var command = new Command(
            Globals.Commands.List,
            "Lists the transforms the client can read, as '<folder>/<transform>'"
        )
        {
            TransformFolderOption,
        };
        command.Aliases.Add(Globals.Commands.ListAlias);
        command.SetAction(serviceProvider.GetCommandAction<ListTransformsAction>());
        return command;
    }

    private static async Task WriteLinesAsync(ICliEnvironment environment, IEnumerable<string> lines)
    {
        await using var stdout = new StreamWriter(environment.OpenStandardOutput(), new UTF8Encoding(false));
        foreach (var line in lines)
        {
            await stdout.WriteAsync(line + "\n");
        }
    }

    public sealed class ListEnvironmentsAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;

        public ListEnvironmentsAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            ILogger<ListEnvironmentsAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            // the server's order (sort order, then name), which is how the admin UI lists them
            var environments = await _apiClient.GetEnvironmentsAsync(ct);
            await WriteLinesAsync(_environment, environments.Select(e => e.Name));
            return Globals.ExitCodes.Success;
        }
    }

    public sealed class ListFoldersAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<ListFoldersAction> _logger;
        private readonly IOptions<ScopeOptions> _scope;

        public ListFoldersAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<ScopeOptions> scope,
            ILogger<ListFoldersAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.FolderNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var scope = _scope.Value;
            var folders = new FolderPaths(await _apiClient.GetFoldersAsync(ct));
            if (scope.Folder != null && folders.Find(scope.Folder) == null)
            {
                _logger.LogError("The folder {folder} does not exist or can't be read.", scope.Folder);
                return Globals.ExitCodes.FolderNotFound;
            }

            await WriteLinesAsync(
                _environment,
                folders.Accessible.Where(f => scope.IsInside(f.Path)).Select(f => scope.Relativize(f.Path))
            );
            return Globals.ExitCodes.Success;
        }
    }

    public sealed class ListSecretsAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<ListSecretsAction> _logger;
        private readonly IOptions<ScopeOptions> _scope;

        public ListSecretsAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<ScopeOptions> scope,
            ILogger<ListSecretsAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.FolderNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var scope = _scope.Value;
            var folderOption = parseResult.GetValue(FolderOption);
            var folders = new FolderPaths(await _apiClient.GetFoldersAsync(ct));

            // without --folder: everything readable, or the scope's folder and its subfolders; '--folder /' is the root
            var folderPath = folderOption != null ? scope.Resolve(folderOption) : scope.Folder;
            var selected = folders.Accessible;
            if (folderPath is { Length: > 0 })
            {
                if (folders.Find(folderPath) is not { } uid)
                {
                    _logger.LogError("The folder {folder} does not exist or can't be read.", folderPath);
                    return Globals.ExitCodes.FolderNotFound;
                }

                if (folderOption != null && !folders.IsAccessible(uid))
                {
                    _logger.LogError("The folder {folder} can't be read.", folderPath);
                    return Globals.ExitCodes.PermissionDenied;
                }

                var path = folders.GetPath(uid);
                selected =
                    folderOption != null
                        ? [(uid, path)]
                        : folders.Accessible.Where(f =>
                            f.Uid == uid || f.Path.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase)
                        );
            }

            var paths = new List<string>();
            foreach (var folder in selected)
            {
                var secrets = await _apiClient.GetSecretsAsync(folder.Uid, ct);
                paths.AddRange(secrets.Select(s => scope.Relativize($"{folder.Path}/{s.Name}")));
            }

            await WriteLinesAsync(_environment, paths.Order(StringComparer.OrdinalIgnoreCase));
            return Globals.ExitCodes.Success;
        }
    }

    public sealed class ListTransformsAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly IOptions<ScopeOptions> _scope;

        public ListTransformsAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<ScopeOptions> scope,
            ILogger<ListTransformsAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _scope = scope;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var scope = _scope.Value;
            var folderOption = parseResult.GetValue(TransformFolderOption);
            // without --folder: everything readable, or the scope's folder; '--folder /' is the root
            var folder = folderOption != null ? scope.Resolve(folderOption) : scope.Folder;
            var transforms = await _apiClient.GetTransformsAsync(folder is { Length: > 0 } ? folder : null, ct);
            await WriteLinesAsync(
                _environment,
                transforms.Select(t => scope.Relativize(t.Path)).Order(StringComparer.OrdinalIgnoreCase)
            );
            return Globals.ExitCodes.Success;
        }
    }
}
