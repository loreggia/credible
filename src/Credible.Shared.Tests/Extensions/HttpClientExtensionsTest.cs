using System.Net;
using Credible.Shared.Extensions;
using Credible.Shared.Models;

namespace Credible.Shared.Tests.Extensions;

public class HttpClientExtensionsTest
{
    public static IEnumerable<Func<(object?, string)>> GetToQueryStringData()
    {
        yield return () => (null, "");
        yield return () => (new { A = (object?)null }, "A=");
        yield return () => (new { A = 1 }, "A=1");
        yield return () => (new { A = "2" }, "A=2");
        yield return () => (new { A = 3, B = "test" }, "A=3&B=test");
        yield return () => (new { Test = Enumerable.Range(0, 5) }, "Test=0&Test=1&Test=2&Test=3&Test=4");
        yield return () => (new { A = "a&b=c d" }, "A=a%26b%3Dc%20d");
        yield return () => (new { A = 1.5 }, "A=1.5");
        yield return () =>
            (
                new { A = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)) },
                "A=2026-01-02T03%3A04%3A05.0000000%2B01%3A00"
            );
    }

    [Test]
    public async Task GetFromJsonAsync()
    {
        var handler = new HttpMessageHandlerMock("""{"registrationEnabled":true}""", HttpStatusCode.OK);
        var client = new HttpClient(handler);

        var request = new { Item = "Value" };
        var result = await client.GetFromJsonAsync(
            "http://test/api/path",
            request,
            GeneratedJsonContext.Default.ServerSettingsResponse
        );

        await Assert.That(result?.RegistrationEnabled).IsTrue();
        await Assert.That(handler.RequestUri?.ToString()).IsEqualTo("http://test/api/path?Item=Value");
        await Assert.That(handler.CallCount).IsEqualTo(1);
    }

    [Test]
    [MethodDataSource(nameof(GetToQueryStringData))]
    public async Task ToQueryString(object? input, string expected)
    {
        var result = input.ToQueryString();
        await Assert.That(result).IsEqualTo(expected);
    }
}
