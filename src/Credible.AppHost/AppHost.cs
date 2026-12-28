var builder = DistributedApplication.CreateBuilder(args);

var dbServer = builder
    .AddPostgres("credible-db-server")
    .WithDbGate()
    .WithAdminer()
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent);
var db = dbServer.AddDatabase("credible-db");

var mailPit = builder.AddMailPit("credible-mailpit");

var server = builder
    .AddDotnetProject("credible-server", "../Credible.Server/Credible.Server.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithEnvironment("Credible__Database__Provider", "PostgreSql")
    .WithEnvironment("ConnectionStrings__Database", db)
    .WithEnvironment("Credible__Email__Smtp__EnableSsl", "false")
    .WithEnvironment("Credible__Email__FromAddress", "credible@aspire.local")
    .WithEnvironment("ConnectionStrings__Smtp", mailPit);

var cliArgs = builder.AddParameter("cli-args", "tc").ExcludeFromManifest();

// the CLI's client credentials: a client created in the local server and its private key (PEM), set in the AppHost's
// user secrets (Parameters:cli-client-id / Parameters:cli-client-key) or entered in the dashboard when missing
var cliClientId = builder.AddParameter("cli-client-id").ExcludeFromManifest();
var cliClientKey = builder.AddParameter("cli-client-key", secret: true).ExcludeFromManifest();

var cli = builder
    .AddDotnetProject("credible-cli", "../Credible.CLI/Credible.CLI.csproj", options =>
        options.ExcludeLaunchProfile = true
    )
    .WithExplicitStart()
    .ExcludeFromManifest()
    .WithReference(server)
    .WaitFor(server)
    .WithEnvironment("Credible__Authentication__ClientId", cliClientId)
    .WithEnvironment("Credible__Authentication__ClientKey", cliClientKey)
    .WithArgs(cliArgs);

// Tolgee, to edit the translations side by side (see "Translations" in CONTRIBUTING.md). It's started from the dashboard
// and keeps running across restarts of the AppHost. There is no login: it's only reachable from this machine, and holds
// nothing but a copy of the texts in the .resx files.
var tolgeeDb = dbServer.AddDatabase("tolgee-db").ExcludeFromManifest();
var tolgee = builder
    .AddContainer("tolgee", "tolgee/tolgee", "v3.269.4")
    .WithExplicitStart()
    .ExcludeFromManifest()
    .WithLifetime(ContainerLifetime.Persistent)
    .WithHttpEndpoint(port: 8086, targetPort: 8080)
    .WithHttpHealthCheck("/actuator/health")
    .WithEnvironment("TOLGEE_POSTGRES_AUTOSTART_ENABLED", "false")
    .WithEnvironment("SPRING_DATASOURCE_URL", tolgeeDb.Resource.JdbcConnectionString)
    .WithEnvironment("SPRING_DATASOURCE_USERNAME", dbServer.Resource.UserNameReference)
    .WithEnvironment("SPRING_DATASOURCE_PASSWORD", dbServer.Resource.PasswordParameter)
    .WithEnvironment("TOLGEE_AUTHENTICATION_ENABLED", "false")
    .WithEnvironment("TOLGEE_TELEMETRY_ENABLED", "false")
    // the first push creates every key at once
    .WithEnvironment("TOLGEE_RATE_LIMITS_GLOBAL_LIMITS", "false")
    .WithEnvironment("TOLGEE_RATE_LIMITS_ENDPOINT_LIMITS", "false")
    .WaitFor(tolgeeDb);

// moves the texts between the .resx files and Tolgee; can also be run in a terminal
foreach (var command in new[] { "push", "pull", "tag" })
{
    builder
        .AddDotnetProject($"tolgee-{command}", "../../scripts/Tolgee.cs")
        .WithArgs(command)
        .WithExplicitStart()
        .ExcludeFromManifest()
        .WithParentRelationship(tolgee)
        .WithEnvironment("TOLGEE_URL", tolgee.GetEndpoint("http"))
        .WaitFor(tolgee);
}

builder.Build().Run();
