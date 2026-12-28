using Credible.Shared.Transport;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var services = builder.Services;

var baseAddress = builder.HostEnvironment.BaseAddress.TrimEnd('/');

var apiBaseAddress = new Uri($"{baseAddress}/api/v1/");

// the sensitive values (e.g. secrets) are sealed between the server and the UI, see TransportProtocol
services.AddSingleton<TransportSessionService>();
services.AddSingleton<ITransportSessionProvider>(sp => sp.GetRequiredService<TransportSessionService>());
services.AddTransient<UiTransportHandler>();
services.AddHttpClient(TransportSessionService.ClientName, client => client.BaseAddress = apiBaseAddress);

services
    .AddHttpClient("Default", options => options.BaseAddress = apiBaseAddress)
    .AddHttpMessageHandler<BaseAddressAuthorizationMessageHandler>()
    .AddHttpMessageHandler<UiTransportHandler>();
services
    .AddHttpClient("Unauthenticated", client => client.BaseAddress = apiBaseAddress)
    .AddHttpMessageHandler<UiTransportHandler>();

builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("Default"));

services.AddOptions();
services.AddOidcAuthentication(options =>
{
    options.ProviderOptions.Authority = builder.HostEnvironment.BaseAddress;
    options.ProviderOptions.ClientId = SharedGlobals.UiClientId;
    options.ProviderOptions.ResponseType = "code";
    options.ProviderOptions.DefaultScopes.Add(SharedGlobals.Scopes.Admin);
    options.ProviderOptions.DefaultScopes.Add(SharedGlobals.Scopes.Api);
    options.ProviderOptions.DefaultScopes.Add(SharedGlobals.Scopes.Roles);

    // From: https://github.com/openiddict/openiddict-samples/blob/dev/samples/Balosar/Balosar.Client/Program.cs
    // Note: response_mode=fragment is the best option for a SPA. Unfortunately, the Blazor WASM authentication stack is impacted by a bug that
    // prevents it from correctly extracting authorization error responses (e.g error=access_denied responses) from the URL fragment. For more
    // information about this bug, visit https://github.com/dotnet/aspnetcore/issues/28344.
    options.ProviderOptions.ResponseMode = "query";
    options.AuthenticationPaths.RemoteRegisterPath = $"{baseAddress}/Identity/Account/Register";
    options.UserOptions.RoleClaim = "role";
});

services.AddScoped<IPermissionsService, PermissionsService>();

services.AddFluentUIComponents(options => options.Localizer = new FluentLocalizer());
services.AddSingleton<IconProvider>();

var host = builder.Build();

await CultureModule.ApplyLanguageAsync(host.Services.GetRequiredService<IJSRuntime>());

await host.RunAsync();
