using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Infrastructure;
using Credible.CLI.Login;
using Credible.CLI.Update;
using Credible.Shared.Models.Authentication;
using Credible.Shared.Models.Connection;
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
    private readonly bool _ownsDirectory = true;

    public CliTestHost()
    {
        Environment = new FakeEnvironment(Directory.CreateTempSubdirectory("credible-cli-tests").FullName);
        // never the user's own profiles
        Environment.Variables[ConfigDirectory.Variable] = Path.Combine(
            Environment.CurrentDirectory,
            ".credible-config"
        );
    }

    private CliTestHost(CliTestHost other, string currentDirectory)
    {
        _ownsDirectory = false;
        Api = other.Api;
        Credentials = other.Credentials;
        Browser = other.Browser;
        Releases = other.Releases;
        Installation = other.Installation;
        Processes = other.Processes;
        Logs = other.Logs;
        Configuration = other.Configuration;
        Environment = new FakeEnvironment(currentDirectory);
        foreach (var (name, value) in other.Environment.Variables)
        {
            Environment.Variables[name] = value;
        }
    }

    public FakeApiClient Api { get; } = new();

    public FakeProcessRunner Processes { get; } = new();

    public FakeCredentialStore Credentials { get; } = new();

    public FakeBrowser Browser { get; } = new();

    /// <summary>
    /// The CLI's releases (<see cref="ReleaseSource"/>), so no test reaches GitHub.
    /// </summary>
    public FakeReleaseServer Releases { get; } = new();

    /// <summary>
    /// The running CLI as <c>update</c> sees it; by default not its own executable, so nothing is replaced.
    /// </summary>
    public FakeInstallation Installation { get; } = new();

    /// <summary>
    /// The server's OpenID Connect endpoints (discovery, token, device, revocation), if a test needs them.
    /// </summary>
    public HttpMessageHandler? AuthenticationServer { get; set; }

    /// <summary>
    /// The CLI's clock, if a test needs another one.
    /// </summary>
    public TimeProvider? TimeProvider { get; set; }

    /// <summary>
    /// A host with the same API, processes, logs and configuration that runs in another directory, e.g. a
    /// subdirectory of this one; it isn't disposed.
    /// </summary>
    public CliTestHost WithCurrentDirectory(string currentDirectory) => new(this, currentDirectory);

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
            ["Credible:Authentication:ClientKey"] = "key.pem",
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
        services.AddSingleton<IProcessRunner>(Processes);
        services.AddSingleton<ICredentialStore>(Credentials);
        services.AddSingleton<IBrowser>(Browser);
        services.AddSingleton<IInstallation>(Installation);
        var releases = Releases;
        services
            .AddHttpClient(ReleaseSource.ClientName)
            .ConfigurePrimaryHttpMessageHandler(() => releases)
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        if (AuthenticationServer != null)
        {
            var handler = AuthenticationServer;
            services
                .AddHttpClient<IAuthenticationApiClient, AuthenticationApiClient>()
                .ConfigurePrimaryHttpMessageHandler(() => handler)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        }

        if (TimeProvider != null)
        {
            services.AddSingleton(TimeProvider);
        }

        var serviceProvider = services.BuildServiceProvider(true);
        Services = serviceProvider;

        return await Program.InvokeAsync(
            Program.CreateRootCommand(serviceProvider),
            args,
            ParseErrors,
            serviceProvider.GetRequiredService<UpdateNotifier>()
        );
    }

    public string PathIn(string relativePath) => Path.Combine(Environment.CurrentDirectory, relativePath);

    public void Dispose()
    {
        (Services as IDisposable)?.Dispose();
        if (_ownsDirectory)
        {
            Directory.Delete(Environment.CurrentDirectory, recursive: true);
        }
    }

    public sealed class FakeBrowser : IBrowser
    {
        public bool IsAvailable { get; set; }

        public List<string> Opened { get; } = [];

        /// <summary>
        /// What the "browser" does with the URL, e.g. follow the sign-in's redirect.
        /// </summary>
        public Action<string>? OnOpen { get; set; }

        public bool TryOpen(string url)
        {
            Opened.Add(url);
            OnOpen?.Invoke(url);
            return true;
        }
    }

    public sealed class FakeEnvironment(string currentDirectory) : ICliEnvironment
    {
        public string CurrentDirectory { get; } = currentDirectory;

        public Dictionary<string, string?> Variables { get; } = new();

        /// <summary>
        /// Everything written to stdout; <see cref="MemoryStream.ToArray"/> still works after the command closed it.
        /// </summary>
        public MemoryStream Stdout { get; } = new();

        public string? GetEnvironmentVariable(string name) => Variables.GetValueOrDefault(name);

        /// <summary>
        /// Redirected by default, so the update hint is off unless a test turns it on.
        /// </summary>
        public bool IsErrorRedirected { get; set; } = true;

        public Stream OpenStandardOutput() => Stdout;

        /// <summary>
        /// Redirected by default, as in a pipeline: nobody answers a question.
        /// </summary>
        public bool IsInputRedirected { get; set; } = true;

        /// <summary>
        /// What the command reads from stdin.
        /// </summary>
        public string Stdin { get; set; } = "";

        public Stream OpenStandardInput() => new MemoryStream(Encoding.UTF8.GetBytes(Stdin));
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

        /// <summary>
        /// Adds a folder the client sees only as the parent of one it can access (no permission, no contents).
        /// </summary>
        public FolderListItem AddParentFolder(string name, FolderListItem? parent = null)
        {
            var folder = new FolderListItem(Guid.NewGuid(), name, parent?.Uid, null, 0, PermissionLevel.None);
            Folders.Add(folder);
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

        /// <summary>
        /// The value requests that were sent, with their file.
        /// </summary>
        public List<(SetSecretValueRequest Request, SecretFileUpload? File)> SetRequests { get; } = [];

        /// <summary>
        /// What setting a value returns, by default a new secret at version 1.
        /// </summary>
        public Func<SetSecretValueRequest, SetSecretValueResponse>? SetResponse { get; set; }

        /// <summary>
        /// Thrown by the write calls when set, e.g. a conflict, while the reads still work.
        /// </summary>
        public Exception? WriteError { get; set; }

        public List<Guid> DeletedSecrets { get; } = [];

        public List<MoveSecretRequest> MovedSecrets { get; } = [];

        public List<RevokeSecretValueRequest> RevokeRequests { get; } = [];

        public List<UnrevokeSecretValueRequest> UnrevokeRequests { get; } = [];

        public List<CreateFolderRequest> CreatedFolders { get; } = [];

        public List<UpdateFolderRequest> UpdatedFolders { get; } = [];

        public List<Guid> DeletedFolders { get; } = [];

        public Task<SetSecretValueResponse> SetSecretValueAsync(
            SetSecretValueRequest request,
            SecretFileUpload? file,
            CancellationToken ct = default
        )
        {
            ThrowIfWriteError();
            SetRequests.Add((request, file));
            return Task.FromResult(
                SetResponse?.Invoke(request)
                    ?? new SetSecretValueResponse(Guid.NewGuid(), request.Path.Split('/')[^1], 1, true)
            );
        }

        public Task DeleteSecretAsync(Guid secretUid, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            DeletedSecrets.Add(secretUid);
            return Task.CompletedTask;
        }

        public Task MoveSecretAsync(MoveSecretRequest request, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            MovedSecrets.Add(request);
            return Task.CompletedTask;
        }

        public Task RevokeSecretAsync(RevokeSecretValueRequest request, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            RevokeRequests.Add(request);
            return Task.CompletedTask;
        }

        public Task UnrevokeSecretAsync(UnrevokeSecretValueRequest request, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            UnrevokeRequests.Add(request);
            return Task.CompletedTask;
        }

        public Task<CreateFolderResponse> CreateFolderAsync(CreateFolderRequest request, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            CreatedFolders.Add(request);
            var folder = new FolderListItem(
                Guid.NewGuid(),
                request.Name,
                request.ParentUid,
                null,
                0,
                PermissionLevel.Write
            );
            Folders.Add(folder);
            FolderSecrets[folder.Uid] = [];
            return Task.FromResult(new CreateFolderResponse(folder.Uid, folder.Name, folder.ParentUid, null, 0));
        }

        public Task UpdateFolderAsync(UpdateFolderRequest request, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            UpdatedFolders.Add(request);
            return Task.CompletedTask;
        }

        public Task DeleteFolderAsync(Guid folderUid, CancellationToken ct = default)
        {
            ThrowIfWriteError();
            DeletedFolders.Add(folderUid);
            return Task.CompletedTask;
        }

        /// <summary>
        /// The number of transforms of each folder, counted with its secrets as its items.
        /// </summary>
        public Dictionary<Guid, int> FolderTransformCounts { get; } = new();

        public Task<long> CountFolderItemsAsync(Guid folderUid, CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult<long>(
                (FolderSecrets.GetValueOrDefault(folderUid)?.Count ?? 0)
                    + FolderTransformCounts.GetValueOrDefault(folderUid)
            );
        }

        private void ThrowIfWriteError()
        {
            ThrowIfError();
            if (WriteError != null)
            {
                throw WriteError;
            }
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

        /// <summary>
        /// The bulk reads, see <see cref="GetSecretValuesAsync"/>.
        /// </summary>
        public List<GetSecretValuesRequest> ValuesRequests { get; } = [];

        /// <summary>
        /// The paths of revoked secrets.
        /// </summary>
        public HashSet<string> Revoked { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Reads each secret like <see cref="GetSecretValueAsync"/>, with an error item instead of an exception.
        /// </summary>
        public async Task<GetSecretValuesResponse> GetSecretValuesAsync(
            GetSecretValuesRequest request,
            CancellationToken ct = default
        )
        {
            ThrowIfError();
            ValuesRequests.Add(request);
            var items = new List<SecretValueItem>();
            foreach (var secret in request.Secrets)
            {
                if (Revoked.Contains(secret.Path))
                {
                    items.Add(
                        new SecretValueItem(secret.Path, null, SecretValueError.Gone, $"{secret.Path} is revoked.")
                    );
                    continue;
                }

                try
                {
                    var value = await GetSecretValueAsync(secret.Path, request.Environment, secret.Version, ct);
                    items.Add(
                        new SecretValueItem(secret.Path, value.Value)
                        {
                            Kind = value.Kind,
                            Uid = value.Uid,
                            Expiry = value.Expiry,
                        }
                    );
                }
                catch (ApiRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
                {
                    items.Add(new SecretValueItem(secret.Path, null, SecretValueError.NotFound, ex.Message));
                }
            }

            return new GetSecretValuesResponse(items);
        }

        public Task<bool> TestConnectionAsync(CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult(ConnectionResult);
        }

        public ConnectionIdentityResponse Identity { get; set; } =
            new(IdentityType.Client, "client", "Test client", null);

        public Task<ConnectionIdentityResponse> GetIdentityAsync(CancellationToken ct = default)
        {
            ThrowIfError();
            return Task.FromResult(Identity);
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
    /// Records the commands of <c>run</c> instead of starting them.
    /// </summary>
    public sealed class FakeProcessRunner : IProcessRunner
    {
        public List<(
            IReadOnlyList<string> Command,
            IReadOnlyDictionary<string, string> Environment,
            string Directory
        )> Runs { get; } = [];

        public int ExitCode { get; set; }

        public Task<int> RunAsync(
            IReadOnlyList<string> command,
            IReadOnlyDictionary<string, string> environment,
            string workingDirectory
        )
        {
            Runs.Add((command, environment, workingDirectory));
            return Task.FromResult(ExitCode);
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

        public void Clear() => _entries.Clear();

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
