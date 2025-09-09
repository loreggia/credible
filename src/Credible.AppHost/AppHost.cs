var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgres("credible-db-server")
    .WithDbGate()
    .WithAdminer()
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .AddDatabase("credible-db");

var mailPit = builder.AddMailPit("credible-mailpit");

var server = builder.AddProject<Projects.Credible_Server>("credible-server")
    .WithReference(db)
    .WaitFor(db)
    .WithEnvironment("Credible__Database__Provider", "PostgreSql")
    .WithEnvironment("ConnectionStrings__Database", db)
    .WithEnvironment("Credible__Email__Smtp__EnableSsl", "false")
    .WithEnvironment("ConnectionStrings__Smtp", mailPit);

#pragma warning disable ASPIREINTERACTION001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
var cliArgs = builder.AddParameter("cli-args", "tc")
    .ExcludeFromManifest();
#pragma warning restore ASPIREINTERACTION001 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.

var cli = builder.AddProject<Projects.Credible_CLI>("credible-cli")
    .WithExplicitStart()
    .ExcludeFromManifest()
    .WithReference(server)
    .WaitFor(server)
    .WithArgs(cliArgs);

builder.Build().Run();
