using Credible.CLI.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Tests.Infrastructure;

public class ServerUrlTests
{
    [Test]
    [Arguments("")]
    [Arguments("localhost:5000/api")]
    public async Task UseServerUrl_WithoutAnAbsoluteUrl_FailsWithAnInvalidArgument(string url)
    {
        await using var serviceProvider = CreateServiceProvider(url);
        var factory = serviceProvider.GetRequiredService<IHttpClientFactory>();

        var exception = await Assert.That(() => factory.CreateClient("server")).Throws<CliException>();

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.LogMessage).IsTrue();
    }

    [Test]
    public async Task UseServerUrl_WithAnAbsoluteUrl_SetsTheBaseAddress()
    {
        await using var serviceProvider = CreateServiceProvider("https://credible.example.com");

        var client = serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient("server");

        await Assert.That(client.BaseAddress).IsEqualTo(new Uri("https://credible.example.com"));
    }

    private static ServiceProvider CreateServiceProvider(string url)
    {
        var services = new ServiceCollection();
        services.AddOptions<ServerOptions>().Configure(o => o.Url = url);
        services.AddHttpClient("server").UseServerUrl();
        return services.BuildServiceProvider();
    }
}
