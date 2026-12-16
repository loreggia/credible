global using System;
global using System.CommandLine;
global using System.CommandLine.Invocation;
global using System.Net.Http.Json;
global using Credible.CLI.Infrastructure;
global using Credible.CLI.Options;
global using Credible.Shared;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;

namespace Credible.CLI;

public static class Globals
{
    public static class Commands
    {
        public const string Create = "create";
        public const string Delete = "delete";
        public const string Environment = "environment";
        public const string EnvironmentAlias = "env";
        public const string Export = "export";
        public const string Folder = "folder";
        public const string GetSecret = "get";
        public const string GetSecretFile = "get-file";
        public const string List = "list";
        public const string Login = "login";
        public const string Logout = "logout";
        public const string ListAlias = "ls";
        public const string Move = "move";
        public const string Pull = "pull";
        public const string Rename = "rename";
        public const string Revoke = "revoke";
        public const string Run = "run";
        public const string Search = "search";
        public const string Secret = "secret";
        public const string SecretVersions = "versions";
        public const string Set = "set";
        public const string SecretAlias = "s";
        public const string TestConnection = "test-connection";
        public const string TestConnectionAlias = "tc";
        public const string Transform = "transform";
        public const string TransformAlias = "t";
        public const string Unrevoke = "unrevoke";
        public const string Update = "update";
        public const string Whoami = "whoami";
    }

    public static class ExitCodes
    {
        // keep in sync with the exit code table in docs/cli/exit-codes.md
        public const int Success = 0;
        public const int UnknownError = 1;
        public const int InvalidArgument = 2;
        public const int ConnectionFailed = 10;
        public const int AuthenticationFailed = 11;
        public const int PermissionDenied = 12;
        public const int RequestFailed = 13;
        public const int FileNotFound = 20;
        public const int TransformFailed = 21;
        public const int TransformNotFound = 22;
        public const int SecretNotFound = 30;
        public const int FolderNotFound = 31;
        public const int SecretRevoked = 32;
        public const int SecretExpired = 33;

        /// <summary>
        /// A change that conflicts with what's there: a name that's taken, a secret of the other kind, a folder that
        /// isn't empty, or a value that's already (or isn't) revoked.
        /// </summary>
        public const int Conflict = 34;

        /// <summary>
        /// <c>update --check</c>: a newer release of the CLI is available.
        /// </summary>
        public const int UpdateAvailable = 40;

        /// <summary>
        /// The update failed: no release for this platform, a checksum that doesn't match, or the executable can't be
        /// replaced.
        /// </summary>
        public const int UpdateFailed = 41;

        /// <summary>
        /// The command of <c>run</c> could not be started, e.g. it doesn't exist (as in POSIX shells).
        /// </summary>
        public const int CommandNotStarted = 127;
    }

    public static class GlobalOptions
    {
        public const string ClientId = "--client-id";
        public const string ClientIdAlias = "-ci";
        public const string ClientKey = "--client-key";
        public const string ClientKeyAlias = "-ck";
        public const string Environment = "--environment";
        public const string EnvironmentAlias = "-e";
        public const string Federated = "--federated";
        public const string FederatedAudience = "--federated-audience";
        public const string FederatedServiceConnection = "--federated-service-connection";
        public const string Manifest = "--manifest";
        public const string ManifestAlias = "-m";
        public const string Profile = "--profile";
        public const string Scope = "--scope";
        public const string Server = "--server";
        public const string ServerAlias = "-s";
        public const string Verbose = "--verbose";
        public const string VerboseAlias = "-v";
    }
}
