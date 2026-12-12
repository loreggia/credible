# .NET

ASP.NET Core and the generic host read their configuration from environment variables too, with `__` for the `:` of a
key: `ConnectionStrings__Db` is `ConnectionStrings:Db`. So a `credible.json` with these names configures the app
without code changes. See [Local development](./) for signing in.

```json
{
  "env": {
    "ConnectionStrings__Db": "MyApp/Db",
    "Payment__ApiKey": "MyApp/PaymentApiKey"
  }
}
```

## `dotnet run`

```sh
credible run -- dotnet run
credible run -- dotnet watch
credible run -- dotnet run --project src/MyApp.Web
```

Environment variables win over `appsettings.json`, `appsettings.Development.json` and the user secrets, so the values
from Credible are used even if those files have others.

In Visual Studio, Rider or VS Code, which start the app themselves, use the [user secrets](#user-secrets) instead.

## User secrets

`export --format dotnet-user-secrets` writes the values into the project's [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets),
which the app reads in the Development environment however it's started, also by an IDE:

```sh
cd src/MyApp.Web
credible export --format dotnet-user-secrets
```

It uses the `UserSecretsId` of the project file in the current directory (create one with `dotnet user-secrets init`),
or of `--user-secrets-id`. `__` in the names becomes `:`, so `ConnectionStrings__Db` is `ConnectionStrings:Db`, and
the file's other entries are kept. Names may contain any character there, e.g. `Payment:ApiKey` directly.

The user secrets are a plain JSON file in your profile (`%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json`, or
`~/.microsoft/usersecrets/<id>/secrets.json`): run the command again when a secret changes.

## Aspire

In an Aspire AppHost, declare the secrets as parameters and pass them on to the resources:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var dbPassword = builder.AddParameter("dbPassword", secret: true);
var paymentApiKey = builder.AddParameter("paymentApiKey", secret: true);

var db = builder.AddPostgres("postgres", password: dbPassword).AddDatabase("db");

builder.AddProject<Projects.MyApp_Web>("web")
    .WithReference(db)
    .WithEnvironment("Payment__ApiKey", paymentApiKey);

builder.Build().Run();
```

A parameter's value is the AppHost's configuration key `Parameters:<name>`, so name the variables accordingly in
`credible.json`:

```json
{
  "env": {
    "Parameters__dbPassword": "MyApp/DbPassword",
    "Parameters__paymentApiKey": "MyApp/PaymentApiKey"
  }
}
```

Then start the AppHost with them:

```sh
credible run -- dotnet run --project src/MyApp.AppHost
```

or write them into the AppHost's user secrets, so that starting it from the IDE works too:

```sh
cd src/MyApp.AppHost
credible export --format dotnet-user-secrets
```

The resources get the values from the AppHost, so only the AppHost needs them.
