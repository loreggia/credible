using System.Net.Http.Headers;
using Credible.CLI.Configuration;

namespace Credible.CLI.Infrastructure;

public sealed class HttpClientProvider : IHttpClientProvider, IDisposable
{
    private HttpClient? _client;

    public HttpClientProvider(IOptions<ServerOptions> options, IAuthenticationService authenticationService)
    {
        Client = new AsyncLazy<HttpClient>(async () =>
        {
            var accessToken = await authenticationService.GetAccessTokenAsync();
            _client = new HttpClient { BaseAddress = new Uri(options.Value.Url) };
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return _client;
        });
    }

    public AsyncLazy<HttpClient> Client { get; }

    public void Dispose()
    {
        _client?.Dispose();
    }
}
