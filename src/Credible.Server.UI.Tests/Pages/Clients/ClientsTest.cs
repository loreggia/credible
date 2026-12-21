using Credible.Server.UI.Pages.Clients.Components;
using Microsoft.Extensions.DependencyInjection;
using ClientsPage = Credible.Server.UI.Pages.Clients.Clients;

namespace Credible.Server.UI.Tests.Pages.Clients;

public class ClientsTest : UiTest
{
    private readonly ClientsApi _api = new();

    public ClientsTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task List_ShowsTheKeys()
    {
        var component = Render<ClientsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("Build agent"));

        await Assert.That(component.Markup).Contains("2 keys (ES256)");
        await Assert.That(FindMenuItems(component, "Manage keys")).Count().IsEqualTo(1);
        await Assert.That(FindMenuItems(component, "Regenerate key")).Count().IsEqualTo(1);
        await Assert.That(FindMenuItems(component, "Federated credentials")).Count().IsEqualTo(1);
        await Assert.That(component.Markup).DoesNotContain("Secret");
    }

    [Test]
    [Arguments("client-1", "client-1")]
    [Arguments("0d6f6c2e-9c1a-4d55-8a9e-2f1d3c4b5a69", "0d6f6c2e…")]
    public async Task ShortId_ShortensOnlyLongIds(string id, string expected)
    {
        await Assert.That(ClientsPage.ShortId(id)).IsEqualTo(expected);
    }

    [Test]
    public async Task Create_GeneratesAKey_AndShowsThePrivateKeyOnce()
    {
        var component = Render<ClientsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("Build agent"));

        await OpenCreateDialogAsync(component);
        await Providers.Find("form fluent-text-input").ChangeAsync("Deployer");
        await Providers.Find("form").SubmitAsync();

        await Providers.WaitForStateAsync(() => Providers.Markup.Contains("Private key of Deployer"));
        await Assert.That(_api.Created!.Name).IsEqualTo("Deployer");
        await Assert.That(_api.Created.PublicKey).IsNull();
        await Assert.That(Providers.Markup).Contains("generated").And.Contains("client-2");
    }

    [Test]
    public async Task Create_OpensASidePanel_WithACreateButton()
    {
        var component = Render<ClientsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("Build agent"));

        await OpenCreateDialogAsync(component);

        await Assert.That(Providers.FindAll("fluent-drawer form")).Count().IsEqualTo(1);
        await Assert.That(SubmitButtonText()).IsEqualTo("Create");
    }

    [Test]
    public async Task Edit_OpensASidePanel_WithASaveButton()
    {
        var component = Render<ClientsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("Build agent"));

        _ = component.FindAll("[aria-label='Edit']").First().ClickAsync(new());
        await Providers.WaitForElementAsync("form");

        await Assert.That(Providers.FindAll("fluent-drawer form")).Count().IsEqualTo(1);
        await Assert.That(SubmitButtonText()).IsEqualTo("Save");
    }

    [Test]
    public async Task Create_WithAPublicKey_SendsIt_AndShowsNoPrivateKey()
    {
        var component = Render<ClientsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("Build agent"));

        await OpenCreateDialogAsync(component);
        await Providers.Find("form fluent-text-input").ChangeAsync("Deployer");
        await ClientKeyInputTest.ChoosePasteAsync(Providers);
        await Providers.Find("form fluent-textarea").ChangeAsync("-----BEGIN PUBLIC KEY-----");
        await Providers.Find("form").SubmitAsync();

        await Providers.WaitForStateAsync(() => _api.Created != null && Providers.FindAll("form").Count == 0);
        await Assert.That(_api.Created!.PublicKey).IsEqualTo("-----BEGIN PUBLIC KEY-----");
        await Assert.That(Providers.Markup).DoesNotContain("Private key of");
    }

    [Test]
    public async Task RegenerateKey_AsksFirst_ThenShowsTheNewPrivateKey()
    {
        var component = Render<ClientsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("Build agent"));

        // not awaited: the click's handler waits for the confirmation
        _ = ClickMenuItemAsync(FindMenuItems(component, "Regenerate key").Single());
        await Providers.WaitForStateAsync(() => FindButton("Regenerate") != null);
        await Assert.That(_api.Requests).DoesNotContain("PUT Clients/client-1/RegenerateKey");
        _ = FindButton("Regenerate")!.ClickAsync(new());

        await Providers.WaitForStateAsync(() => Providers.Markup.Contains("Private key of Build agent"));
        await Assert.That(_api.Requests).Contains("PUT Clients/client-1/RegenerateKey");
        await Assert.That(Providers.Markup).Contains("generated");
    }

    private async Task OpenCreateDialogAsync(IRenderedComponent<ClientsPage> component)
    {
        _ = component.FindAll("fluent-button").Single(b => b.TextContent.Trim() == "Create client").ClickAsync(new());
        await Providers.WaitForElementAsync("form");
        await Assert.That(Providers.FindComponents<ClientKeyInput>()).Count().IsEqualTo(1);
    }

    private string? SubmitButtonText() =>
        Providers.FindAll("fluent-button[type='submit']").SingleOrDefault()?.TextContent.Trim();

    private AngleSharp.Dom.IElement? FindButton(string text) =>
        Providers.FindAll("fluent-button, button").LastOrDefault(b => b.TextContent.Trim() == text);
}
