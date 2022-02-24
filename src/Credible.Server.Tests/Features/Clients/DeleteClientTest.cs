using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Clients
{
    public class DeleteClientTest : FeatureTest
    {
        public DeleteClientTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task Delete()
        {
            var client = await SendAsync(new CreateClientRequest("Test"));

            var request = new DeleteClientRequest(client.Id);
            await SendAsync(request);

            var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var app = await applicationManager.FindByClientIdAsync(client.Id);
            Assert.Null(app);
        }

        [Fact]
        public async Task DeleteNonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteClientRequest("test")));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteClientRequest("")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteClientRequest(null!)));
        }
    }
}
