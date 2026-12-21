using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Components;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models.Clients;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Clients;

public class ClientKeysDialogTest : UiTest
{
    private readonly ClientsApi _api = new();

    public ClientKeysDialogTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task RemoveKey_AsksFirst_ThenRemovesIt()
    {
        await ShowAsync(ClientsApi.Key1, ClientsApi.Key2);

        _ = FindByLabel(Providers, "Remove key key-1").ClickAsync(new());
        await Providers.WaitForStateAsync(() => FindButton("Remove") != null);
        _ = FindButton("Remove")!.ClickAsync(new());

        await Providers.WaitForStateAsync(() => _api.Requests.Contains("DELETE Clients/client-1/Keys/key-1"));
        await Providers.WaitForStateAsync(() => !Providers.Markup.Contains("key-1"));
        await Assert.That(Providers.Markup).Contains("key-2");
        // the last key stays
        await Assert.That(Providers.FindAll("[aria-label^='Remove key']")).IsEmpty();
    }

    [Test]
    public async Task TheLastKey_CantBeRemoved()
    {
        await ShowAsync(ClientsApi.Key1);

        await Assert.That(Providers.Markup).Contains("key-1");
        await Assert.That(Providers.FindAll("[aria-label^='Remove key']")).IsEmpty();
    }

    [Test]
    public async Task AddGeneratedKey_ShowsThePrivateKey()
    {
        await ShowAsync(ClientsApi.Key1);

        _ = FindButton("Add Key")!.ClickAsync(new());

        await Providers.WaitForStateAsync(() => Providers.Markup.Contains("key-3"));
        await Assert.That(_api.Added).IsEqualTo(new AddClientKeyRequest("client-1"));
        await Assert.That(Providers.Markup).Contains("generated");
        await Assert.That(ToastMessages).Contains("Key added.");
    }

    [Test]
    public async Task AddPublicKey_SendsIt()
    {
        await ShowAsync(ClientsApi.Key1);

        await ClientKeyInputTest.ChoosePasteAsync(Providers);
        await Providers.Find("fluent-textarea").ChangeAsync("-----BEGIN PUBLIC KEY-----");
        _ = FindButton("Add Key")!.ClickAsync(new());

        await Providers.WaitForStateAsync(() => Providers.Markup.Contains("key-3"));
        await Assert.That(_api.Added!.PublicKey).IsEqualTo("-----BEGIN PUBLIC KEY-----");
        await Assert.That(Providers.Markup).DoesNotContain("generated");
    }

    private async Task ShowAsync(params ClientKeyInfo[] keys)
    {
        var client = new Client
        {
            Id = "client-1",
            Name = "Build agent",
            Keys = keys,
        };
        _ = Providers.InvokeAsync(() =>
            Context
                .Services.GetRequiredService<IDialogService>()
                .ShowPanelAsync<ClientKeysDialog>("Panel", options =>
                {
                    options.Parameters.Add(nameof(ClientKeysDialog.Client), client);
                })
        );
        await Providers.WaitForElementAsync("fluent-drawer-body");
    }

    private AngleSharp.Dom.IElement? FindButton(string text) =>
        Providers.FindAll("fluent-button, button").LastOrDefault(b => b.TextContent.Trim() == text);
}
