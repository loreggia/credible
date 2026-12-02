var builder = DistributedApplication.CreateBuilder(args);

var db = builder
    .AddPostgres("credible-db-server")
    .WithDbGate()
    .WithAdminer()
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .AddDatabase("credible-db");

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

builder.Build().Run();
