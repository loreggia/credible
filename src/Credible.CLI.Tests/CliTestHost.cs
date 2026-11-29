using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Infrastructure;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Credible.CLI.Tests;

/// <summary>
/// Runs the CLI like <see cref="Program.Main"/> does (same services, commands and parsing), with a fake API client,
/// a fake process environment and captured logs.
/// </summary>
public sealed class CliTestHost : IDisposable
{
    public CliTestHost()
    {
        Environment = new FakeEnvironment(Directory.CreateTempSubdirectory("credible-cli-tests").FullName);
    }

    public FakeApiClient Api { get; } = new();

    public FakeEnvironment Environment { get; }

    public LogCollector Logs { get; } = new();

    public StringWriter ParseErrors { get; } = new();

    /// <summary>
    /// Configuration that would come from appsettings.json or environment variables.
    /// </summary>
    public Dictionary<string, string?> Configuration { get; } =
        new()
        {
            ["Credible:Server:Url"] = "https://credible.test",
            ["Credible:Authentication:ClientId"] = "client",
            ["Credible:Authentication:ClientSecret"] = "secret",
        };

    public IServiceProvider? Services { get; private set; }

    public string Stdout => Encoding.UTF8.GetString(Environment.Stdout.ToArray());

    public async Task<int> RunAsync(params string[] args)
    {
        var configurationManager = new ConfigurationManager();
        configurationManager.AddInMemoryCollection(Configuration);

        var services = new ServiceCollection();
        Program.ConfigureServices(services, configurationManager);
        services.AddLogging(logging => logging.ClearProviders().AddProvider(Logs));
        services.AddSingleton<IApiClient>(Api);
        services.AddSingleton<ICliEnvironment>(Environment);

        var serviceProvider = services.BuildServiceProvider(true);
        Services = serviceProvider;

        return await Program.InvokeAsync(Program.CreateRootCommand(serviceProvider), args, ParseErrors);
    }

    public string PathIn(string relativePath) => Path.Combine(Environment.CurrentDirectory, relativePath);

    public void Dispose()
    {
        (Services as IDisposable)?.Dispose();
        Directory.Delete(Environment.CurrentDirectory, recursive: true);
    }

    public sealed class FakeEnvironment(string currentDirectory) : ICliEnvironment
    {
        public string CurrentDirectory { get; } = currentDirectory;

        public Dictionary<string, string?> Variables { get; } = new();

        public List<(string Name, string? Value, EnvironmentVariableTarget Target)> SetVariables { get; } = [];

        /// <summary>
        /// Everything written to stdout; <see cref="MemoryStream.ToArray"/> still works after the command closed it.
        /// </summary>
        public MemoryStream Stdout { get; } = new();

        public string? GetEnvironmentVariable(string name) => Variables.GetValueOrDefault(name);

        public Stream OpenStandardOutput() => Stdout;

        public void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target) =>
            SetVariables.Add((name, value, target));
    }

    public sealed class FakeApiClient : IApiClient
    {
        public Dictionary<string, FakeSecret> Secrets { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Files overridden per environment, by secret path and environment name.
        /// </summary>
        public Dictionary<(string Path, string Environment), (string Name, byte[] Content)> FileOverrides { get; } =
            new();

        public Dictionary<string, ExecuteTransformResponse> Transforms { get; } = new();

        public List<EnvironmentListItem> Environments { get; } = [];

        public List<FolderListItem> Folders { get; } = [];

        /// <summary>
        /// The secrets of each folder, for the list commands.
        /// </summary>
        public Dictionary<Guid, List<SecretListItem>> FolderSecrets { get; } = new();

        public FolderListItem AddFolder(string name, FolderListItem? parent = null, params string[] secrets)
        {
            var folder = new FolderListItem(Guid.NewGuid(), name, parent?.Uid, null, 0, PermissionLevel.Read);
            Folders.Add(folder);
            FolderSecrets[folder.Uid] = secrets.Select(s => new SecretListItem(Guid.NewGuid(), s)).ToList();
            return folder;
        }

        public List<ExecuteTransformRequest> TransformRequests { get; } = [];

        /// <summary>
        /// Thrown by every call when set, e.g. to simulate a failed connection.
        /// </summary>
        public Exception? Error { get; set; }

        /// <summary>
        /// When set, downloads write this many bytes and then fail.
        /// </summary>
        public int? FailDownloadAfterBytes { get; set; }

        public bool ConnectionResult { get; set; } = true;

        public Uri? BaseAddress => new("https://credible.test");

        /// <summary>
        /// The expiry of a secret's default value, by its path.
        /// </summary>
        public Dictionary<string, SecretExpiry> Expiries { get; } = new();

        public FakeSecret AddSecret(string path, string? value)
        {
            var secret = new FakeSecret(Guid.NewGuid(), path.Split('/')[^1], value, null, null);
            Secrets[path] = secret;
            return secret;
        }

        public FakeSecret AddFileSecret(string path, string fileName, byte[] content)
        {
            var secret = new FakeSecret(Guid.NewGuid(), path.Split('/')[^1], null, fileName, content);
            Secrets[path] = secret;
            return secret;
        }

        /// <summary>
        /// The environment of each file that was downloaded.
        /// </summary>
        public List<string?> DownloadEnvironments { get; } = [];

        /// <summary>
        /// The version of each file that was downloaded.
        /// </summary>
        public List<int?> DownloadVersions { get; } = [];

        /// <summary>
        /// Old values by secret path and version, for reads with a version.
        /// </summary>
        public Dictionary<(string Path, int Version), string> OldValues { get; } = new();

        /// <summary>
        /// The versions of each secret, by its uid, as the server lists them.
        /// </summary>
        public Dictionary<Guid, List<SecretVersionListItem>> Versions { get; } = new();

        /// <summary>
        /// The environment of each version list that was read.
        /// </summary>
        public List<string?> VersionEnvironments { get; } = [];

        public Task<IReadOnlyList<SecretVersionListItem>> GetSecretVersionsAsync(
            Guid secretUid,
            string? environment,
            CancellationToken ct = default
        )
        {
            ThrowIfError();
            VersionEnvironments.Add(environment);
            return Task.FromResult<IReadOnlyList<SecretVersionListItem>>(Versions.GetValueOrDefault(secretUid) ?? []);
        }

        public async Task DownloadSecretFileAsync(
            Guid secretUid,
            string? environment,
            int? version,
            Stream destination,
            CancellationToken ct = default
        )
        {
            ThrowIfError();
            DownloadEnvironments.Add(environment);
            DownloadVersions.Add(version);
            var (path, secret) = Secrets.FirstOrDefault(s => s.Value.Uid == secretUid);
            var content = (path, secret) switch
            {
                (null, _) => throw NotFound("The secret does not exist."),
                _ when environment != null && FileOverrides.TryGetValue((path, environment), out var file) =>
                    file.Content,
                _ => secret.Content ?? throw NotFound("The secret has no file."),
            };

            if (FailDownloadAfterBytes is { } bytes)
            {
                await destination.WriteAsync(content.AsMemory(0, bytes), ct);
                throw new HttpRequestException("The connection was reset.");
            }

            await destination.WriteAsync(content, ct);
        }

        public Task<ExecuteTransformResponse> ExecuteTransformAsync(
            ExecuteTransformRequest request,
            CancellationToken ct = default
        )
        {
            ThrowIfError();
            TransformRequests.Add(request);
            return Task.FromResult(
                Transforms.GetValueOrDefault(request.UidOrName)
                    ?? throw NotFound($"The transform {request.UidOrName} does not exist.")
            );
        }

        /// <summary>
        /// What the search returns.
        /// </summary>
        public SearchResponse SearchResponse { get; set; } = new([]);

        /// <summary>
        /// The queries and takes of the searches.
        /// </summary>
        public List<(string Query, int Take)> Searches { get; } = [];

        public Task<SearchResponse> SearchAsync(string query, int take, CancellationToken ct = default)
        {
            ThrowIfError();
            Searches.Add((query, take));
            return Task.FromResult(SearchResponse);
        }

        public Task<IReadOnlyList<EnvironmentListItem>> GetEnvironmentsAsync(CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult<IReadOnlyList<EnvironmentListItem>>(Environments);
        }

        public Task<IReadOnlyList<FolderListItem>> GetFoldersAsync(CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult<IReadOnlyList<FolderListItem>>(Folders);
        }

        public Task<IReadOnlyList<SecretListItem>> GetSecretsAsync(Guid folderUid, CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult<IReadOnlyList<SecretListItem>>(
                FolderSecrets.GetValueOrDefault(folderUid) ?? throw NotFound("Not found")
            );
        }

        /// <summary>
        /// Lists <see cref="Transforms"/>, whose keys are the paths, filtered by folder like the server.
        /// </summary>
        public Task<IReadOnlyList<TransformListItem>> GetTransformsAsync(
            string? folder = null,
            CancellationToken ct = default
        )
        {
            ThrowIfError();
            return Task.FromResult<IReadOnlyList<TransformListItem>>(
                Transforms
                    .Keys.Where(path =>
                        folder == null || path.StartsWith(folder.Trim('/') + "/", StringComparison.OrdinalIgnoreCase)
                    )
                    .Select(path => new TransformListItem(Guid.NewGuid(), path.Split('/')[^1], path))
                    .ToList()
            );
        }

        /// <summary>
        /// Values overridden per environment, by secret path and environment name.
        /// </summary>
        public Dictionary<(string Path, string Environment), string> Overrides { get; } = new();

        /// <summary>
        /// The environment of each secret value that was read.
        /// </summary>
        public List<string?> ValueEnvironments { get; } = [];

        public Task<GetSecretValueResponse> GetSecretValueAsync(
            string path,
            string? environment,
            int? version = null,
            CancellationToken ct = default
        )
        {
            ThrowIfError();
            ValueEnvironments.Add(environment);
            var secret = Secrets.GetValueOrDefault(path) ?? throw NotFound($"The secret {path} does not exist.");
            if (version is { } number && secret.FileName is null)
            {
                return Task.FromResult(
                    new GetSecretValueResponse(
                        secret.Uid,
                        secret.Name,
                        OldValues.GetValueOrDefault((path, number))
                            ?? throw NotFound($"The secret {path} has no version {number}.")
                    )
                    {
                        Version = number,
                    }
                );
            }
            if (secret.FileName is not null)
            {
                var (name, content, source) =
                    environment != null && FileOverrides.TryGetValue((path, environment), out var file)
                        ? (file.Name, file.Content, SecretValueSource.Override)
                        : (secret.FileName, secret.Content!, SecretValueSource.Default);
                return Task.FromResult(
                    new GetSecretValueResponse(
                        secret.Uid,
                        secret.Name,
                        null,
                        source,
                        SecretKind.File,
                        new SecretFileInfo(name, "application/octet-stream", content.Length)
                    )
                );
            }

            return Task.FromResult(
                environment != null && Overrides.TryGetValue((path, environment), out var overridden)
                    ? new GetSecretValueResponse(secret.Uid, secret.Name, overridden, SecretValueSource.Override)
                    : new GetSecretValueResponse(secret.Uid, secret.Name, secret.Value)
                    {
                        Expiry = Expiries.GetValueOrDefault(path),
                    }
            );
        }

        public Task<bool> TestConnectionAsync(CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult(ConnectionResult);
        }

        private static ApiRequestException NotFound(string message) => new(HttpStatusCode.NotFound, message);

        private void ThrowIfError()
        {
            if (Error is not null)
            {
                throw Error;
            }
        }
    }

    /// <summary>
    /// A secret of the fake API: a value secret, or a file secret when it has a file name.
    /// </summary>
    public sealed record FakeSecret(Guid Uid, string Name, string? Value, string? FileName, byte[]? Content);

    public sealed class LogCollector : ILoggerProvider
    {
        private readonly ConcurrentQueue<(LogLevel Level, string Message)> _entries = new();

        public IReadOnlyList<(LogLevel Level, string Message)> Entries => _entries.ToList();

        public IEnumerable<string> Errors => Entries.Where(e => e.Level >= LogLevel.Error).Select(e => e.Message);

        public ILogger CreateLogger(string categoryName) => new Logger(_entries);

        public void Dispose() { }

        private sealed class Logger(ConcurrentQueue<(LogLevel, string)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter
            ) => entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }
}
