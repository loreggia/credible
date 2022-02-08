using Microsoft.Extensions.Options;

namespace Credible.CLI.Infrastructure;

public class HttpClientProvider : IDisposable
{
    private readonly AuthenticationService _authenticationService;
    private readonly IOptions<ServerOptions> _options;
    private HttpClient? _client;

    public HttpClientProvider(IOptions<ServerOptions> options, AuthenticationService authenticationService)
    {
        _options = options;
        _authenticationService = authenticationService;
    }

    public HttpClient Create()
    {
        return _client ??= new HttpClient
        {
            BaseAddress = new Uri(_options.Value.Url)
        };
    }

    public async Task<HttpClient> CreateAuthenticatedAsync()
    {
        var client = Create();
        await _authenticationService.AuthenticateClientAsync(client);
        return client;
    }

    public void Dispose()
    {
        _client?.Dispose();
    }
}
