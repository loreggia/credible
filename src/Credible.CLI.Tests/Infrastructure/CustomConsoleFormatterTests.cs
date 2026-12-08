using Credible.CLI.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Credible.CLI.Tests.Infrastructure;

public class CustomConsoleFormatterTests
{
    [Test]
    public async Task LongMessages_AreNotWrapped()
    {
        // e.g. the sign-in URL of credible login, which must stay whole to be copied
        var url =
            "https://credible.example.com/connect/authorize?"
            + string.Join("&", Enumerable.Range(0, 20).Select(i => $"p{i}=value{i}"));
        using var output = new StringWriter();

        new CustomConsoleFormatter().Write(
            new LogEntry<string>(LogLevel.Information, "Credible", default, url, null, (s, _) => s),
            null,
            output
        );

        await Assert.That(output.ToString().TrimEnd()).Contains(url);
    }
}
