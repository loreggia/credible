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

    private static readonly Guid FileSecretUid = Guid.NewGuid();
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
                        SecretKind.Value,
                        "value",
                        null,
                        [new SecretEnvironmentValue(Production, "production", "prod value")]
                    ),
                    GeneratedJsonContext.Default.GetSecretResponse
                ),
                ("GET", var path) when path == $"/api/v1/Secrets/{FileSecretUid}" => JsonContent.Create(
                    new GetSecretResponse(
                        FileSecretUid,
                        FolderUid,
                        "cert",
                        SecretKind.File,
                        null,
                        new SecretFileInfo("file.txt", "text/plain", 4300),
                        [
                            new SecretEnvironmentValue(
                                Production,
                                "production",
                                null,
                                new SecretFileInfo("prod.txt", "text/plain", 12)
                            ),
                        ]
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
                ("PUT", _) => Save(request),
                ("POST", "/api/v1/Secrets") => Save(request),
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

        var component = await RenderDialogAsync(FileSecretUid);
        component.Render();

        await Assert.That(ImportCount(Module)).IsEqualTo(1);
    }

    [Test]
    public async Task Download_TriggersTheDownloadWithAOneTimeToken()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var download = module.SetupVoid("triggerFileDownload", _ => true);
        download.SetVoidResult();

        var component = await RenderDialogAsync(FileSecretUid);
        await FindByLabel(component, "Download").ClickAsync(new());

        var invocation = download.Invocations.Single();
        await Assert.That(invocation.Arguments.Count).IsEqualTo(2);
        await Assert
            .That(invocation.Arguments[0])
            .IsEqualTo($"https://server/api/v1/Secrets/File/{FileSecretUid}?ott=one-time-token");
        await Assert.That(invocation.Arguments[1]).IsEqualTo("file.txt");
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task DownloadOverride_DownloadsTheEnvironmentsFile()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var download = module.SetupVoid("triggerFileDownload", _ => true);
        download.SetVoidResult();

        var component = await RenderDialogAsync(FileSecretUid);
        await FindByLabel(component, "Download for production").ClickAsync(new());

        var invocation = download.Invocations.Single();
        await Assert
            .That(invocation.Arguments[0])
            .IsEqualTo($"https://server/api/v1/Secrets/File/{FileSecretUid}?environment=production&ott=one-time-token");
        await Assert.That(invocation.Arguments[1]).IsEqualTo("prod.txt");
    }

    [Test]
    public async Task FileSecret_ShowsItsFilesInsteadOfValues()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync(FileSecretUid);

        await Assert.That(component.Find("[data-default-file] [data-file-name]").TextContent).IsEqualTo("file.txt");
        await Assert.That(component.Markup).Contains("4.2 KB");
        await Assert
            .That(component.Find("[data-override='production'] [data-file-name]").TextContent)
            .IsEqualTo("prod.txt");
        await Assert.That(component.FindAll("[aria-label='Show value']")).IsEmpty();
    }

    [Test]
    public async Task FileSecret_SavedWithoutNewFiles_SendsNoFilesAndKeepsTheOverride()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync(FileSecretUid);
        await component.Find("form").SubmitAsync();

        await component.WaitForStateAsync(() => _savedRequest != null);
        await Assert.That(_savedRequest).Contains(Production.ToString()).And.DoesNotContain("filename=");
        await Assert.That(_savedRequest).Contains("\"value\":null");
    }

    [Test]
    public async Task ImportFails_ShowsAnErrorAndDownloadIsNotAvailable()
    {
        FailImport(Module, "not found");

        var component = await RenderDialogAsync(FileSecretUid);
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

        var component = await RenderDialogAsync(FileSecretUid);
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

    [Test]
    public async Task NewFileSecret_UploadsTheChosenFile()
    {
        Context.JSInterop.SetupModule(Module);

        var provider = Providers;
        _ = provider.InvokeAsync(() =>
            Context
                .Services.GetRequiredService<IDialogService>()
                .ShowDrawerAsync<EditSecretDialog>(options =>
                {
                    options.Header.Title = "Upload File";
                    options.Parameters.Add(nameof(EditSecretDialog.FolderUid), FolderUid);
                    options.Parameters.Add(nameof(EditSecretDialog.Kind), SecretKind.File);
                })
        );
        await provider.WaitForElementAsync("[data-default-file]");

        await provider.Find("input[aria-label='Name'], fluent-text-input").ChangeAsync(new() { Value = "Cert" });
        var input = provider.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>().First();
        input.UploadFiles(InputFileContent.CreateFromText("file content", "cert.pem"));
        await provider.WaitForStateAsync(() =>
            provider.Find("[data-default-file] [data-file-name]").TextContent == "cert.pem"
        );

        await provider.Find("form").SubmitAsync();

        await provider.WaitForStateAsync(() => _savedRequest != null);
        await Assert.That(_savedRequest).Contains("name=default").And.Contains("filename=cert.pem");
        await Assert.That(_savedRequest).Contains("file content");
    }

    private HttpContent Save(HttpRequestMessage request)
    {
        _savedRequest = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        return new StringContent("");
    }

    private async Task<IRenderedComponent<FluentProviders>> RenderDialogAsync(Guid? secretUid = null)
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
                    options.Parameters.Add(nameof(EditSecretDialog.SecretUid), secretUid ?? SecretUid);
                })
        );
        await provider.WaitForElementAsync("[data-override]");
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
