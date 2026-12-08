using System.Net;
using System.Net.Sockets;
using System.Text;
using Credible.CLI.Login;

namespace Credible.CLI.Tests.Login;

public class LoopbackListenerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Redirect_WithTheState_ReturnsTheCode()
    {
        using var listener = new LoopbackListener();
        using var timeout = new CancellationTokenSource(Timeout);
        var wait = listener.WaitForCodeAsync("the-state", timeout.Token);

        using var http = new HttpClient();
        var response = await http.GetAsync($"{listener.RedirectUri}?code=the%2Bcode&state=the-state");

        await Assert.That(await wait).IsEqualTo("the+code");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("You can close this tab");
        await Assert.That(listener.RedirectUri).StartsWith("http://127.0.0.1:");
        await Assert.That(listener.RedirectUri).EndsWith("/callback");
    }

    [Test]
    public async Task OtherRequests_GetA404_AndTheListenerKeepsWaiting()
    {
        using var listener = new LoopbackListener();
        using var timeout = new CancellationTokenSource(Timeout);
        var wait = listener.WaitForCodeAsync("the-state", timeout.Token);

        using var http = new HttpClient();
        var favicon = await http.GetAsync($"http://127.0.0.1:{listener.Port}/favicon.ico");
        var callbackPrefix = await http.GetAsync($"http://127.0.0.1:{listener.Port}/callbacks?code=x&state=the-state");
        await http.GetAsync($"{listener.RedirectUri}?code=code&state=the-state");

        await Assert.That(favicon.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(callbackPrefix.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await wait).IsEqualTo("code");
    }

    [Test]
    public async Task OtherRequests_WhoseConnectionIsReset_DontEndTheWait()
    {
        using var listener = new LoopbackListener();
        using var timeout = new CancellationTokenSource(Timeout);
        var wait = listener.WaitForCodeAsync("the-state", timeout.Token);

        // e.g. a favicon request the browser gives up on: the 404 can't be written
        for (var i = 0; i < 5; i++)
        {
            await SendAndResetAsync(listener, "/favicon.ico");
        }

        using var http = new HttpClient { Timeout = Timeout };
        await http.GetAsync($"{listener.RedirectUri}?code=code&state=the-state");

        await Assert.That(await wait).IsEqualTo("code");
    }

    [Test]
    [Arguments("code=code&state=other-state")]
    [Arguments("code=code")]
    // e.g. another program or a web page that found the port: it can't end the sign-in
    [Arguments("error=access_denied&state=other-state")]
    public async Task Redirect_WithAnotherState_GetsA400_AndTheListenerKeepsWaiting(string query)
    {
        using var listener = new LoopbackListener();
        using var timeout = new CancellationTokenSource(Timeout);
        var wait = listener.WaitForCodeAsync("the-state", timeout.Token);

        using var http = new HttpClient { Timeout = Timeout };
        var other = await http.GetAsync($"{listener.RedirectUri}?{query}");
        await http.GetAsync($"{listener.RedirectUri}?code=the-code&state=the-state");

        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await wait).IsEqualTo("the-code");
    }

    [Test]
    public async Task Redirect_WhoseConnectionIsReset_StillReturnsTheCode()
    {
        using var listener = new LoopbackListener();
        using var timeout = new CancellationTokenSource(Timeout);
        var wait = listener.WaitForCodeAsync("the-state", timeout.Token);

        // e.g. the tab was closed: the page can't be sent, but the code arrived
        await SendAndResetAsync(listener, "/callback?code=the-code&state=the-state");

        await Assert.That(await wait).IsEqualTo("the-code");
    }

    [Test]
    public async Task Redirect_WithAnError_FailsWithItsDescription()
    {
        using var listener = new LoopbackListener();
        using var timeout = new CancellationTokenSource(Timeout);
        var wait = listener.WaitForCodeAsync("the-state", timeout.Token);

        using var http = new HttpClient();
        var response = await http.GetAsync(
            $"{listener.RedirectUri}?error=access_denied&error_description=%3Cb%3EThe+user+said+no%3C%2Fb%3E&state=the-state"
        );

        var exception = await Assert.ThrowsAsync<CliException>(() => wait);
        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(exception.Message).Contains("<b>The user said no</b>");
        // shown in the browser, encoded
        var page = await response.Content.ReadAsStringAsync();
        await Assert.That(page).Contains("&lt;b&gt;The user said no&lt;/b&gt;");
    }

    [Test]
    public async Task Cancellation_StopsTheWait()
    {
        using var listener = new LoopbackListener();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            listener.WaitForCodeAsync("the-state", cancellation.Token)
        );
    }

    /// <summary>
    /// Sends a GET request and resets the connection without waiting for the response.
    /// </summary>
    private static async Task SendAndResetAsync(LoopbackListener listener, string target)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, listener.Port);
        await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"GET {target} HTTP/1.1\r\nHost: x\r\n\r\n"));
        client.LingerState = new LingerOption(true, 0);
        client.Close();
    }
}
