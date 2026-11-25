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

var cli = builder
    .AddDotnetProject("credible-cli", "../Credible.CLI/Credible.CLI.csproj", options =>
        options.ExcludeLaunchProfile = true
    )
    .WithExplicitStart()
    .ExcludeFromManifest()
    .WithReference(server)
    .WaitFor(server)
    .WithArgs(cliArgs);

builder.Build().Run();
