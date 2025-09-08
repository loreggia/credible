var builder = DistributedApplication.CreateBuilder(args);

builder.AddProject<Projects.Credible_Server>("credible-server");

builder.Build().Run();
