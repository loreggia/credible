using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Credible.CLI.Login;

/// <summary>
/// Receives the browser's redirect after the sign-in on <c>http://127.0.0.1:&lt;port&gt;/callback</c>, a free port
/// (RFC 8252). A small HTTP listener of its own rather than <see cref="HttpListener"/>, which on Windows needs a URL
/// reservation for 127.0.0.1.
/// </summary>
public sealed class LoopbackListener : IDisposable
{
    public const string CallbackPath = "/callback";

    private const int MaxRequestHeadLength = 16 * 1024;

    private readonly TcpListener _listener;

    public LoopbackListener()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>
    /// The redirect URI of the authorization request.
    /// </summary>
    public string RedirectUri => $"http://127.0.0.1:{Port}{CallbackPath}";

    /// <summary>
    /// Waits for the redirect to the callback and returns its authorization code. Other requests (e.g. a favicon) get a
    /// 404, and a redirect whose state isn't <paramref name="state"/> a 400, and the listener keeps waiting; a redirect
    /// with an error, or without a code, fails with <see cref="Globals.ExitCodes.AuthenticationFailed"/>.
    /// </summary>
    /// <param name="state">The state of the authorization request.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    public async Task<string> WaitForCodeAsync(string state, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var client = await _listener.AcceptTcpClientAsync(cancellationToken);
            await using var stream = client.GetStream();

            string? target;
            using (var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(10));
                try
                {
                    target = await ReadTargetAsync(stream, requestTimeout.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // a connection that sends nothing, e.g. a browser's speculative one
                    continue;
                }
                catch (IOException)
                {
                    continue;
                }
            }

            if (
                target == null
                || !target.StartsWith(CallbackPath, StringComparison.Ordinal)
                || (target.Length > CallbackPath.Length && target[CallbackPath.Length] != '?')
            )
            {
                await TryRespondAsync(
                    stream,
                    404,
                    "Not found",
                    "This page belongs to the Credible CLI's sign-in.",
                    cancellationToken
                );
                continue;
            }

            var query = ParseQuery(target[CallbackPath.Length..].TrimStart('?'));

            // not the redirect of this sign-in: anything on this computer (another program, a web page) can reach the
            // port, so it doesn't end the sign-in either
            if (!query.TryGetValue("state", out var receivedState) || receivedState != state)
            {
                await TryRespondAsync(
                    stream,
                    400,
                    "Sign-in failed",
                    "The response doesn't belong to this sign-in.",
                    cancellationToken
                );
                continue;
            }

            if (query.TryGetValue("error", out var error))
            {
                var description = query.GetValueOrDefault("error_description") is { Length: > 0 } d ? d : error;
                await TryRespondAsync(stream, 400, "Sign-in failed", description, cancellationToken);
                throw new CliException(
                    Globals.ExitCodes.AuthenticationFailed,
                    logMessage: true,
                    $"The sign-in failed: {description}"
                );
            }

            if (!query.TryGetValue("code", out var code) || string.IsNullOrEmpty(code))
            {
                await TryRespondAsync(stream, 400, "Sign-in failed", "The response has no code.", cancellationToken);
                throw new CliException(
                    Globals.ExitCodes.AuthenticationFailed,
                    logMessage: true,
                    "The sign-in response has no code."
                );
            }

            await TryRespondAsync(
                stream,
                200,
                "Signed in",
                "The Credible CLI is signed in. You can close this tab and go back to the terminal.",
                cancellationToken
            );
            return code;
        }
    }

    public void Dispose() => _listener.Dispose();

    /// <summary>
    /// The request target of a GET request (e.g. <c>/callback?code=...</c>), or null for another method.
    /// </summary>
    private static async Task<string?> ReadTargetAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[MaxRequestHeadLength];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            length += read;
            // the request line and headers are complete; a GET has no body
            if (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) >= 0)
            {
                break;
            }
        }

        var head = Encoding.ASCII.GetString(buffer, 0, length);
        var requestLine = head.Split("\r\n", 2)[0].Split(' ');
        return requestLine is ["GET", var target, ..] ? target : null;
    }

    public static Dictionary<string, string> ParseQuery(string query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var name = Decode(parts[0]);
            // a repeated parameter is invalid in OAuth; the first one counts
            values.TryAdd(name, parts.Length > 1 ? Decode(parts[1]) : "");
        }

        return values;

        static string Decode(string value) => Uri.UnescapeDataString(value.Replace('+', ' '));
    }

    /// <summary>
    /// Sends the page of the response, unless the browser closed the connection meanwhile (e.g. of a favicon request,
    /// or a tab closed after the redirect): the result of the request counts either way.
    /// </summary>
    private static async Task TryRespondAsync(
        NetworkStream stream,
        int status,
        string title,
        string message,
        CancellationToken cancellationToken
    )
    {
        var body = Encoding.UTF8.GetBytes(
            $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="utf-8"><title>{WebUtility.HtmlEncode(title)} - Credible</title></head>
            <body style="font-family: system-ui, sans-serif; margin: 3rem auto; max-width: 36rem;">
            <h1>{WebUtility.HtmlEncode(title)}</h1>
            <p>{WebUtility.HtmlEncode(message)}</p>
            </body>
            </html>
            """
        );
        var reason = status switch
        {
            200 => "OK",
            400 => "Bad Request",
            _ => "Not Found",
        };
        var head = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status} {reason}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\n"
                + "Cache-Control: no-store\r\nConnection: close\r\n\r\n"
        );
        try
        {
            await stream.WriteAsync(head, cancellationToken);
            await stream.WriteAsync(body, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        catch (IOException) { }
    }
}
