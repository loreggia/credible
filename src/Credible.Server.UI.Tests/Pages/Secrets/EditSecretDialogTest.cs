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

    // when the value secret's default value expired, at a time that isn't the start of a day
    private static readonly DateTimeOffset ExpiredAt = new(2026, 1, 15, 8, 30, 0, TimeSpan.Zero);

    private string? _savedRequest;

    // the files the dialog downloaded, as path and query
    private readonly List<string> _downloads = [];

    // the server's answer to saving the secret
    private readonly SaveAnswer _save = new();

    public EditSecretDialogTest()
    {
        var api = new RoutingHandler(
            request =>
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
                        )
                        {
                            Expiry = new SecretExpiry(ExpiredAt, true, false),
                        },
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
                    ("GET", var path) when path == $"/api/v1/Secrets/File/{FileSecretUid}" => Download(request),
                    _ => null,
                },
            request =>
                _save.Error != null
                && request.Method != HttpMethod.Get
                && request.RequestUri!.AbsolutePath.Contains("Secrets")
                    ? HttpStatusCode.BadRequest
                    : HttpStatusCode.OK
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
    public async Task Download_FetchesTheFileAndSavesIt()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var save = module.SetupVoid("saveFile", _ => true);
        save.SetVoidResult();

        var component = await RenderDialogAsync(FileSecretUid);
        await FindByLabel(component, "Download").ClickAsync(new());

        // through the API's client, whose transport handler opens the sealed file
        await Assert.That(_downloads).IsEquivalentTo([$"/api/v1/Secrets/File/{FileSecretUid}"]);
        var invocation = save.Invocations.Single();
        await Assert.That(invocation.Arguments[0]).IsEqualTo("file.txt");
        await Assert.That(invocation.Arguments[1]).IsEqualTo("text/plain");
        await Assert.That((byte[])invocation.Arguments[2]!).IsEquivalentTo("content"u8.ToArray());
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task DownloadOverride_DownloadsTheEnvironmentsFile()
    {
        var module = Context.JSInterop.SetupModule(Module);
        var save = module.SetupVoid("saveFile", _ => true);
        save.SetVoidResult();

        var component = await RenderDialogAsync(FileSecretUid);
        await FindByLabel(component, "Download for production").ClickAsync(new());

        await Assert.That(_downloads).IsEquivalentTo([$"/api/v1/Secrets/File/{FileSecretUid}?environment=production"]);
        await Assert.That(save.Invocations.Single().Arguments[0]).IsEqualTo("prod.txt");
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
        await Assert.That(FormErrorText(component)).Contains("not found");

        await FindByLabel(component, "Download").ClickAsync(new());

        await Assert.That(FormErrorText(component)).IsEqualTo("File download is not available.");
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task DownloadFails_ShowsAnError()
    {
        var module = Context.JSInterop.SetupModule(Module);
        module.SetupVoid("saveFile", _ => true).SetException(new JSException("blocked"));

        var component = await RenderDialogAsync(FileSecretUid);
        var button = FindByLabel(component, "Download");
        await button.ClickAsync(new());

        await Assert.That(FormErrorText(component)).Contains("blocked");
        await Assert.That(ToastMessages).IsEmpty();
        // the dialog isn't left loading
        await Assert.That(FindByLabel(component, "Download").HasAttribute("disabled")).IsFalse();
    }

    [Test]
    public async Task SaveRefused_ShowsTheServersErrorInTheDialog()
    {
        Context.JSInterop.SetupModule(Module);
        _save.Error = new ErrorResponse("Invalid request", new ErrorDetail("'Name' is too long.", "Name"));

        var component = await RenderDialogAsync();
        await component.Find("form").SubmitAsync();

        await Assert.That(FormErrorText(component)).StartsWith("Invalid request").And.Contains("'Name' is too long.");
        await Assert.That(ToastMessages).IsEmpty();
        // the dialog stays open, so the user can fix the form
        await Assert.That(component.FindAll("form")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task SaveAfterAnError_ClearsTheErrorAndConfirms()
    {
        Context.JSInterop.SetupModule(Module);
        _save.Error = new ErrorResponse("Invalid request");

        var component = await RenderDialogAsync();
        await component.Find("form").SubmitAsync();
        _save.Error = null;
        await component.Find("form").SubmitAsync();

        component.WaitForState(() => component.FindAll("form").Count == 0);
        await Assert.That(ToastMessages).IsEquivalentTo(["Changes saved."]);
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
    public async Task SavedSecret_HasASaveButton_AndEachOverrideInACard()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();

        await Assert.That(SubmitButtonText(component)).IsEqualTo("Save");
        var card = component.Find("[data-override='production']");
        await Assert.That(card.ClassList.Contains("fluent-card")).IsTrue();
        // the override's buttons and expiry are in its card
        await Assert.That(card.QuerySelectorAll("[aria-label='Show production value']")).Count().IsEqualTo(1);
        await Assert.That(card.QuerySelectorAll("[aria-label='Remove production override']")).Count().IsEqualTo(1);
        await Assert.That(card.QuerySelectorAll("[data-expiry='production']")).Count().IsEqualTo(1);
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
    public async Task ExpiredValue_ShowsANote_AndKeepsItsExpiryWhenSaved()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        await component.WaitForElementAsync("[data-expired-note]");
        await component.Find("form").SubmitAsync();

        await component.WaitForStateAsync(() => _savedRequest != null);
        await Assert.That(_savedRequest).Contains("\"expiresAt\":\"2026-01-15T08:30:00+00:00\"");
    }

    [Test]
    public async Task ClearedExpiry_IsSavedAsNone()
    {
        Context.JSInterop.SetupModule(Module);

        var component = await RenderDialogAsync();
        await component.WaitForElementAsync("[data-expired-note]");
        await FindByLabel(component, "Clear the expiry of the default value").ClickAsync(new());
        await component.Find("form").SubmitAsync();

        await component.WaitForStateAsync(() => _savedRequest != null);
        await Assert.That(_savedRequest).DoesNotContain("2026-01-15");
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
        await Assert.That(SubmitButtonText(provider)).IsEqualTo("Create");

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

    private static string? SubmitButtonText(IRenderedComponent<FluentProviders> provider) =>
        provider.FindAll("fluent-button[type='submit']").SingleOrDefault()?.TextContent.Trim();

    private HttpContent Save(HttpRequestMessage request)
    {
        _savedRequest = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        return _save.Error == null
            ? new StringContent("")
            : JsonContent.Create(_save.Error, GeneratedJsonContext.Default.ErrorResponse);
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

    private ByteArrayContent Download(HttpRequestMessage request)
    {
        _downloads.Add(request.RequestUri!.PathAndQuery);
        return new ByteArrayContent("content"u8.ToArray()) { Headers = { ContentType = new("text/plain") } };
    }

    private sealed class SaveAnswer
    {
        /// <summary>
        /// The error the server answers with, or null when saving succeeds.
        /// </summary>
        public ErrorResponse? Error { get; set; }
    }

    private sealed class RoutingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpContent?> _route;
        private readonly Func<HttpRequestMessage, HttpStatusCode> _status;

        public RoutingHandler(
            Func<HttpRequestMessage, HttpContent?> route,
            Func<HttpRequestMessage, HttpStatusCode> status
        )
        {
            _route = route;
            _status = status;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                _route(request) is { } content
                    ? new HttpResponseMessage(_status(request)) { Content = content }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
            );
    }
}
