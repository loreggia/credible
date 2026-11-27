using System.Net;
using System.Net.Http.Json;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class EditSecretDialogTest : UiTest
{
    private const string Module = "./js/FileDownload.js";

    private static readonly Guid FileUid = Guid.NewGuid();
    private static readonly Guid FolderUid = Guid.NewGuid();
    private static readonly Guid SecretUid = Guid.NewGuid();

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
                        [new SecretFile(FileUid, "file.txt", "text/plain", DateTimeOffset.Now)]
                    ),
                    GeneratedJsonContext.Default.GetSecretResponse
                ),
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
        provider.WaitForElement("[data-file]");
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
