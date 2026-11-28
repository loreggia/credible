using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class RevokeSecretDialogTest : UiTest
{
    private static readonly Guid SecretUid = Guid.NewGuid();

    private readonly Api _api = new();

    public RevokeSecretDialogTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task Revoke_SendsTheEnvironmentAndReason()
    {
        await ShowAsync("staging");

        Providers.Find("textarea, fluent-textarea").Change("leaked");
        Providers.FindAll("fluent-button").Single(b => b.TextContent.Trim() == "Revoke").Click();
        Providers.WaitForAssertion(() => Assert.NotNull(_api.Request));

        await Assert.That(_api.Request!.SecretUid).IsEqualTo(SecretUid);
        await Assert.That(_api.Request.Environment).IsEqualTo("staging");
        await Assert.That(_api.Request.Reason).IsEqualTo("leaked");
        await Assert.That(ToastMessages).Contains("Value revoked.");
    }

    [Test]
    public async Task Refused_ShowsTheErrorInTheDialog()
    {
        _api.Status = HttpStatusCode.BadRequest;
        await ShowAsync(null);

        Providers.FindAll("fluent-button").Single(b => b.TextContent.Trim() == "Revoke").Click();
        Providers.WaitForElement("[data-testid='form-error']");

        await Assert.That(FormErrorText(Providers)).Contains("The value is already revoked.");
        await Assert.That(ToastMessages).IsEmpty();
    }

    private async Task ShowAsync(string? environment)
    {
        var dialogService =
            Context.Services.GetRequiredService<Microsoft.FluentUI.AspNetCore.Components.IDialogService>();
        _ = Providers;
        // the dialog's task completes when it closes, so it isn't awaited
        _ = dialogService.ShowDialogAsync<RevokeSecretDialog>(options =>
        {
            options.Parameters.Add(nameof(RevokeSecretDialog.SecretUid), SecretUid);
            options.Parameters.Add(nameof(RevokeSecretDialog.SecretName), "Db");
            options.Parameters.Add(nameof(RevokeSecretDialog.Environment), environment);
        });
        Providers.WaitForElement("fluent-dialog-body");
        await Task.CompletedTask;
    }

    private sealed class Api : HttpMessageHandler
    {
        public RevokeSecretValueRequest? Request { get; private set; }

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri!.AbsolutePath != $"/api/v1/Secrets/{SecretUid}/Revoke")
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (Status != HttpStatusCode.OK)
            {
                return new HttpResponseMessage(Status)
                {
                    Content = JsonContent.Create(
                        new ErrorResponse("The value is already revoked."),
                        GeneratedJsonContext.Default.ErrorResponse
                    ),
                };
            }

            Request = await request.Content!.ReadFromJsonAsync(
                GeneratedJsonContext.Default.RevokeSecretValueRequest,
                cancellationToken
            );
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
