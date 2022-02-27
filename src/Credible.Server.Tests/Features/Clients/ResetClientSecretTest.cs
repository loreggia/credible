using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Clients
{
    public class ResetClientSecretTest : FeatureTest
    {
        public ResetClientSecretTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new ResetClientSecretRequest("asdf")));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task ResetSecret()
        {
            var client = await SendAsync(new CreateClientRequest("Test"));
            var initialSecret = client.Secret;

            var request = new ResetClientSecretRequest(client.Id);
            var response = await SendAsync(request);

            Assert.NotNull(response.Secret);
            Assert.NotEqual(initialSecret, response.Secret);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ResetClientSecretRequest("")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ResetClientSecretRequest(null!)));
        }
    }
}
