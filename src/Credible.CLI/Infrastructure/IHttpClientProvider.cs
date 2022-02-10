namespace Credible.CLI.Infrastructure;

public interface IHttpClientProvider
{
    AsyncLazy<HttpClient> Client { get; }
}
