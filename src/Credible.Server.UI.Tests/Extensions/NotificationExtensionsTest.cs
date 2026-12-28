using System.Net;
using Credible.Server.UI.Extensions;
using Credible.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Extensions;

/// <summary>
/// Toasts show the server's error message instead of the HTTP status, and aborted requests aren't shown.
/// </summary>
public class NotificationExtensionsTest : UiTest
{
    [Test]
    public async Task HandleResponse_ErrorResponse_ShowsTheServersMessage()
    {
        var response = Response(
            HttpStatusCode.BadRequest,
            JsonContent.Create(
                new ErrorResponse("A file secret needs a file."),
                GeneratedJsonContext.Default.ErrorResponse
            )
        );

        await HandleAsync(response);

        await Assert.That(ToastMessages).IsEquivalentTo(["A file secret needs a file."]);
    }

    [Test]
    public async Task HandleResponse_ValidationErrors_ShowsTheDetails()
    {
        var response = Response(
            HttpStatusCode.BadRequest,
            JsonContent.Create(
                new ErrorResponse(
                    "Invalid request",
                    new ErrorDetail("'Name' must not be empty.", "Name"),
                    new ErrorDetail("'Value' is too long.", "Value")
                ),
                GeneratedJsonContext.Default.ErrorResponse
            )
        );

        await HandleAsync(response);

        await Assert.That(ToastMessages).IsEquivalentTo(["Invalid request"]);
        await Assert
            .That(Providers.Find("fluent-toast-b [id$='-body']").TextContent.Trim())
            .IsEqualTo("'Name' must not be empty. 'Value' is too long.");
    }

    [Test]
    [Arguments("a<b")]
    [Arguments("<b>ü</b> & <img src=x onerror=alert(1)>")]
    public async Task ShowError_ShowsMarkupAsText(string text)
    {
        _ = Providers;

        await Context.Services.GetRequiredService<INotificationService>().ShowErrorAsync(text, text);

        await Assert.That(ToastMessages).IsEquivalentTo([text]);
        await Assert.That(Providers.Find("fluent-toast-b [id$='-body']").TextContent.Trim()).IsEqualTo(text);
    }

    [Test]
    public async Task HandleResponse_NoErrorBody_ShowsTheStatus()
    {
        await HandleAsync(Response(HttpStatusCode.BadGateway, new StringContent("<html>proxy error</html>")));

        await Assert.That(ToastMessages).IsEquivalentTo(["The request failed: Bad Gateway"]);
    }

    [Test]
    public async Task HandleResponse_Success_ConfirmsTheSave()
    {
        await HandleAsync(Response(HttpStatusCode.OK, new StringContent("")));

        await Assert.That(ToastMessages).IsEquivalentTo(["Changes saved."]);
    }

    [Test]
    public async Task HandleException_Cancellation_ShowsNothing()
    {
        _ = Providers;
        var notifications = Context.Services.GetRequiredService<INotificationService>();

        // e.g. a data grid aborts its request when it loads newer data
        await Providers.InvokeAsync(() => notifications.HandleExceptionAsync(new TaskCanceledException()));

        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task HandleException_Timeout_IsShown()
    {
        var timeout = new TaskCanceledException("timed out", new TimeoutException());

        _ = Providers;
        var notifications = Context.Services.GetRequiredService<INotificationService>();
        await Providers.InvokeAsync(() => notifications.HandleExceptionAsync(timeout));
        Providers.WaitForState(() => ToastMessages.Count > 0);

        await Assert.That(ToastMessages).IsEquivalentTo(["An error occurred: timed out"]);
    }

    private static HttpResponseMessage Response(HttpStatusCode status, HttpContent content) =>
        new(status)
        {
            Content = content,
            RequestMessage = new HttpRequestMessage(HttpMethod.Put, "https://server/api/v1/Secrets"),
        };

    private async Task HandleAsync(HttpResponseMessage response)
    {
        _ = Providers;
        var notifications = Context.Services.GetRequiredService<INotificationService>();
        await Providers.InvokeAsync(() => notifications.HandleResponseAsync(response));
        Providers.WaitForState(() => ToastMessages.Count > 0);
    }
}
