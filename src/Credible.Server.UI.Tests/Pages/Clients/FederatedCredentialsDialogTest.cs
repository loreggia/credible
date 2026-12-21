using AngleSharp.Dom;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Components;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models.Clients;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Clients;

public class FederatedCredentialsDialogTest : UiTest
{
    private readonly ClientsApi _api = new();

    public FederatedCredentialsDialogTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task ListsTheCredentials()
    {
        await ShowAsync();

        await Assert.That(Providers.Markup).Contains("GitHub main");
        await Assert.That(Providers.Markup).Contains("repo:acme/app:ref:refs/heads/main");
        await Assert.That(Providers.Markup).Contains("Never");
        await Assert.That(_api.Requests).Contains("GET Clients/Federation");
    }

    [Test]
    public async Task Add_WithTheGitHubPreset_SendsTheSubject()
    {
        await ShowAsync();

        _ = FindButton("Add credential")!.ClickAsync(new());
        await Providers.WaitForStateAsync(() => FindInput("Repository") != null);
        await FindInput("Name")!.ChangeAsync("Web deploy");
        await FindInput("Repository")!.ChangeAsync("acme/web");
        await Assert.That(Providers.Markup).Contains("repo:acme/web:ref:refs/heads/main");
        await Providers.Find("form").SubmitAsync();

        await Providers.WaitForStateAsync(() =>
            Providers.Markup.Contains("Web deploy") && FindInput("Repository") == null
        );
        await Assert
            .That(_api.SavedCredential)
            .IsEquivalentTo(
                new SaveFederatedCredentialRequest(
                    "client-1",
                    null,
                    "Web deploy",
                    FederatedProvider.GitHub,
                    "https://token.actions.githubusercontent.com",
                    "https://server/",
                    "repo:acme/web:ref:refs/heads/main",
                    new Dictionary<string, string>()
                )
            );
        await Assert.That(_api.Requests).Contains("POST Clients/client-1/FederatedCredentials");
    }

    [Test]
    public async Task Edit_PutsTheChanges()
    {
        await ShowAsync();

        _ = FindByLabel(Providers, "Edit GitHub main").ClickAsync(new());
        await Providers.WaitForStateAsync(() => FindInput("Repository") != null);
        await Assert.That(FindInput("Repository")!.GetAttribute("value")).IsEqualTo("acme/app");
        await FindInput("Name")!.ChangeAsync("GitHub release");
        await Providers.Find("form").SubmitAsync();

        await Providers.WaitForStateAsync(() =>
            Providers.Markup.Contains("GitHub release") && FindInput("Repository") == null
        );
        await Assert
            .That(_api.Requests)
            .Contains($"PUT Clients/client-1/FederatedCredentials/{ClientsApi.Federated1.Uid}");
        await Assert.That(_api.SavedCredential!.Uid).IsEqualTo(ClientsApi.Federated1.Uid);
        await Assert.That(_api.SavedCredential.Subject).IsEqualTo(ClientsApi.Federated1.Subject);
    }

    [Test]
    public async Task Save_ShowsTheServersError()
    {
        _api.SaveError = "The issuer isn't one of the server's allowed issuers.";
        await ShowAsync();

        _ = FindButton("Add credential")!.ClickAsync(new());
        await Providers.WaitForStateAsync(() => FindInput("Repository") != null);
        await FindInput("Name")!.ChangeAsync("Web deploy");
        await FindInput("Repository")!.ChangeAsync("acme/web");
        await Providers.Find("form").SubmitAsync();

        await Providers.WaitForStateAsync(() => Providers.Markup.Contains("allowed issuers."));
        // the dialog stays open
        await Assert.That(FindInput("Repository")).IsNotNull();
    }

    [Test]
    public async Task Remove_AsksFirst_ThenRemovesIt()
    {
        await ShowAsync();

        _ = FindByLabel(Providers, "Remove GitHub main").ClickAsync(new());
        await Providers.WaitForStateAsync(() => FindButton("Remove") != null);
        _ = FindButton("Remove")!.ClickAsync(new());

        await Providers.WaitForStateAsync(() =>
            _api.Requests.Contains($"DELETE Clients/client-1/FederatedCredentials/{ClientsApi.Federated1.Uid}")
        );
        await Providers.WaitForStateAsync(() => !Providers.Markup.Contains("GitHub main"));
        await Assert.That(ToastMessages).Contains("Federated credential removed.");
    }

    private async Task ShowAsync()
    {
        var client = new Client { Id = "client-1", Name = "Build agent" };
        _ = Providers.InvokeAsync(() =>
            Context
                .Services.GetRequiredService<IDialogService>()
                .ShowPanelAsync<FederatedCredentialsDialog>("Panel", options =>
                {
                    options.Parameters.Add(nameof(FederatedCredentialsDialog.Client), client);
                })
        );
        await Providers.WaitForStateAsync(() => Providers.Markup.Contains("GitHub main"));
    }

    /// <summary>
    /// The text input of a field; the field's label points to it.
    /// </summary>
    private IElement? FindInput(string label) =>
        Providers
            .FindAll("fluent-field > label")
            .Where(l => l.TextContent.Trim() == label)
            .Select(l => l.ParentElement!.QuerySelector($"fluent-text-input[id='{l.GetAttribute("for")}']"))
            .LastOrDefault(e => e != null);

    private IElement? FindButton(string text) =>
        Providers.FindAll("fluent-button, button").LastOrDefault(b => b.TextContent.Trim() == text);
}
