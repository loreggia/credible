using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class EditSecretDialogTest : UiTest
{
    private const string Module = "./js/FileDownload.js";

    private static readonly Guid FileUid = Guid.NewGuid();
    private static readonly Guid Production = Guid.NewGuid();
    private static readonly Guid Staging = Guid.NewGuid();
    private static readonly Guid FolderUid = Guid.NewGuid();
    private static readonly Guid SecretUid = Guid.NewGuid();

    private string? _savedRequest;

    public EditSecretDialogTest()
    {
        var api = new RoutingHandler(request =>
            (request.Method.Method, request.RequestUri!.AbsolutePath) switch
            {
                ("GET", var path) when path == $"/api/v1/Secrets/{SecretUid}" => JsonContent.Create(
                    new GetSecretResponse(
                        SecretUid,
                        FolderUid,
                        "name",
                        "value",
                        [new SecretFile(FileUid, "file.txt", "text/plain", DateTimeOffset.Now)],
                        [new SecretEnvironmentValue(Production, "production", "prod value")]
                    ),
                    GeneratedJsonContext.Default.GetSecretResponse
                ),
                ("GET", "/api/v1/Environments") => JsonContent.Create(
                    new ListResponse<EnvironmentListItem>(
                        2,
                        [
                            new EnvironmentListItem(Staging, "staging", null, 1),
                            new EnvironmentListItem(Production, "production", null, 2),
                        ]
                    ),
                    GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                ),
                ("PUT", var path) when path == $"/api/v1/Secrets/{SecretUid}" => Save(request),
                ("POST", "/connect/ott") => JsonContent.Create("one-time-token", GeneratedJsonContext.Default.String),
                _ => null,
            }
        );
        Context.Services.AddSingleton(new HttpClient(api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task ImportsTheModuleOnce()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        component.Render();

        await Assert.That(ImportCount(Module)).IsEqualTo(1);
    }

    [Test]
    public async Task Download_TriggersTheDownloadWithAOneTimeToken()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var download = module.SetupVoid("triggerFileDownload", _ => true);
        download.SetVoidResult();

        var component = await RenderDialogAsync();
        await FindByLabel(component, "Download").ClickAsync(new());

        var invocation = download.Invocations.Single();
        await Assert.That(invocation.Arguments.Count).IsEqualTo(2);
        await Assert
            .That(invocation.Arguments[0])
            .IsEqualTo($"https://server/api/v1/Secrets/File/{FileUid}?ott=one-time-token");
        await Assert.That(invocation.Arguments[1]).IsEqualTo("file.txt");
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task ImportFails_ShowsAnErrorAndDownloadIsNotAvailable()
    {
        FailImport(Module, "not found");

        var component = await RenderDialogAsync();
        await FindByLabel(component, "Download").ClickAsync(new());

        var messages = ToastMessages.ToList();
        await Assert.That(messages).Count().IsEqualTo(2);
        await Assert.That(messages[0]).Contains("not found");
        await Assert.That(messages[1]).IsEqualTo("File download is not available.");
    }

    [Test]
    public async Task DownloadFails_ShowsAnError()
    {
        var module = Context.JSInterop.SetupModule(Module);
        module.SetupVoid("triggerFileDownload", _ => true).SetException(new JSException("blocked"));

        var component = await RenderDialogAsync();
        var button = FindByLabel(component, "Download");
        await button.ClickAsync(new());

        await Assert.That(ToastMessages.Single()).Contains("blocked");
        // the dialog isn't left loading
        await Assert.That(FindByLabel(component, "Download").HasAttribute("disabled")).IsFalse();
    }

    [Test]
    public async Task ShowsTheOverrides_AndOffersTheOtherEnvironments()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        await component.WaitForElementAsync("[data-override='production']");

        await Assert.That(component.Markup).Contains("Add Override");
        await Assert.That(component.FindAll("[data-override]")).Count().IsEqualTo(1);
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task Override_CanBeShownOnItsOwn()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        await component.WaitForElementAsync("[data-override='production']");
        await FindByLabel(component, "Show production value").ClickAsync(new());

        await Assert.That(component.FindAll("[aria-label='Hide production value']")).Count().IsEqualTo(1);
        // the default value stays hidden
        await Assert.That(component.FindAll("[aria-label='Show value']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task RemovedOverride_IsLeftOutWhenSaving()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        await component.WaitForElementAsync("[data-override='production']");
        await FindByLabel(component, "Remove production override").ClickAsync(new());
        await component.Find("form").SubmitAsync();

        await component.WaitForStateAsync(() => _savedRequest != null);
        await Assert.That(_savedRequest).Contains("\"overrides\":[]");
    }

    [Test]
    public async Task KeptOverride_IsSaved()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        await component.WaitForElementAsync("[data-override='production']");
        await component.Find("form").SubmitAsync();

        await component.WaitForStateAsync(() => _savedRequest != null);
        await Assert.That(_savedRequest).Contains(Production.ToString()).And.Contains("prod value");
    }

    private HttpContent Save(HttpRequestMessage request)
    {
        _savedRequest = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        return new StringContent("");
    }

    private async Task<IRenderedComponent<FluentProviders>> RenderDialogAsync()
    {
        // as in the app: shown by the dialog service, rendered by the provider; the task completes when it's closed
        var provider = Providers;
        _ = provider.InvokeAsync(() =>
            Context
                .Services.GetRequiredService<IDialogService>()
                .ShowDrawerAsync<EditSecretDialog>(options =>
                {
                    options.Header.Title = "Edit";
                    options.Parameters.Add(nameof(EditSecretDialog.FolderUid), FolderUid);
                    options.Parameters.Add(nameof(EditSecretDialog.SecretUid), SecretUid);
                })
        );
        await provider.WaitForElementAsync("[data-file]");
        return provider;
    }

    private sealed class RoutingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpContent?> _route;

        public RoutingHandler(Func<HttpRequestMessage, HttpContent?> route)
        {
            _route = route;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                _route(request) is { } content
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = content }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
            );
    }
}
