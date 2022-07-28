using Credible.Server.UI;
using Credible.Server.UI.Utilities;
using Credible.Shared;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var services = builder.Services;

var baseAddress = new Uri($"{builder.HostEnvironment.BaseAddress.TrimEnd('/')}/api/v1/");
services.AddHttpClient("Default", options => options.BaseAddress = baseAddress)
    .AddHttpMessageHandler<BaseAddressAuthorizationMessageHandler>();
services.AddHttpClient("Unauthenticated", client => client.BaseAddress = baseAddress);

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
    // Note: response_mode=fragment is the best option for a SPA. Unfortunately, the Blazor WASM
    // authentication stack is impacted by a bug that prevents it from correctly extracting
    // authorization error responses (e.g error=access_denied responses) from the URL fragment.
    // For more information about this bug, visit https://github.com/dotnet/aspnetcore/issues/28344.
    options.ProviderOptions.ResponseMode = "query";
    options.AuthenticationPaths.RemoteRegisterPath = $"{builder.HostEnvironment.BaseAddress}/Identity/Account/Register";
    options.UserOptions.RoleClaim = "role";
});

services.AddMudServices();
services.AddSingleton(new IconProvider(typeof(Icons.Filled)));

await builder.Build().RunAsync();
