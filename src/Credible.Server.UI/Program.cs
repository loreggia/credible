using Blazorise;
using Blazorise.Bootstrap;
using Blazorise.Icons.FontAwesome;
using Credible.Server.UI;
using Credible.Server.UI.Utilities;
using Credible.Shared;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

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
    options.ProviderOptions.Authority = "https://localhost:5063/";
    options.ProviderOptions.ClientId = "Credible.Server.UI";
    options.ProviderOptions.ResponseType = "code";
    options.ProviderOptions.DefaultScopes.Add(Globals.Scopes.Admin);
    options.ProviderOptions.DefaultScopes.Add(Globals.Scopes.Api);

    // From: https://github.com/openiddict/openiddict-samples/blob/dev/samples/Balosar/Balosar.Client/Program.cs
    // Note: response_mode=fragment is the best option for a SPA. Unfortunately, the Blazor WASM
    // authentication stack is impacted by a bug that prevents it from correctly extracting
    // authorization error responses (e.g error=access_denied responses) from the URL fragment.
    // For more information about this bug, visit https://github.com/dotnet/aspnetcore/issues/28344.
    options.ProviderOptions.ResponseMode = "query";
    options.AuthenticationPaths.RemoteRegisterPath = "https://localhost:44310/Identity/Account/Register";
});

services
    .AddBlazorise(options =>
    {
        options.ChangeTextOnKeyPress = true;
    })
    //.AddAntDesignProviders()
    //.AddBulmaProviders()
    .AddBootstrapProviders()
    .AddFontAwesomeIcons();

services.AddSingleton<SnackbarStackProvider>();

await builder.Build().RunAsync();
