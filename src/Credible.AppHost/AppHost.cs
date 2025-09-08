var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgres("credible-db-server")
    .WithDbGate()
    .WithAdminer()
    .AddDatabase("credible-db");

var mailPit = builder.AddMailPit("credible-mailpit");

builder.AddProject<Projects.Credible_Server>("credible-server")
    .WithReference(db)
    .WaitFor(db)
    .WithEnvironment("Credible__Database__Provider", "PostgreSql")
    .WithEnvironment("ConnectionStrings__Database", db)
    .WithEnvironment("Credible__Email__Smtp__EnableSsl", "false")
    .WithEnvironment("ConnectionStrings__Smtp", mailPit)
    ;

builder.Build().Run();
