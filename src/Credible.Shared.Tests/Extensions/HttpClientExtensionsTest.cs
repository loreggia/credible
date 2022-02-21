using System.Net;
using Credible.Shared.Extensions;
using Credible.Tests.Common;
using Xunit;

namespace Credible.Shared.Tests.Extensions
{
    public class HttpClientExtensionsTest
    {
        public static IEnumerable<object?[]> ToQueryStringData
        {
            get
            {
                yield return new object?[] { null, "" };
                yield return new object?[] { new { A = (object?)null }, "A=" };
                yield return new object?[] { new { A = 1 }, "A=1" };
                yield return new object?[] { new { A = "2" }, "A=2" };
                yield return new object?[] { new { A = 3, B = "test" }, "A=3&B=test" };
                yield return new object?[] { new { Test = Enumerable.Range(0, 5) }, "Test=0&Test=1&Test=2&Test=3&Test=4" };
            }
        }

        [Fact]
        public async Task GetFromJsonAsync()
        {
            var handler = new HttpMessageHandlerMock("true", HttpStatusCode.OK);
            var client = new HttpClient(handler);

            var request = new { Item = "Value" };
            var result = await client.GetFromJsonAsync<bool>("http://test/api/path", request);

            Assert.True(result);
            Assert.Equal("http://test/api/path?Item=Value", handler.RequestUri?.ToString());
            Assert.Equal(1, handler.CallCount);
        }

        [Theory]
        [MemberData(nameof(ToQueryStringData))]
        public void ToQueryString(object? input, string expected)
        {
            var result = input.ToQueryString();
            Assert.Equal(expected, result);
        }
    }
}
