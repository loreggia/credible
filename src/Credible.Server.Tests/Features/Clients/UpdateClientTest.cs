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
    public class UpdateClientTest : FeatureTest
    {
        public UpdateClientTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UpdateClientRequest("invalid-id", "Name")));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task Update()
        {
            var client = await SendAsync(new CreateClientRequest("Name"));

            var request = new UpdateClientRequest(client.Id, "NewName");
            await SendAsync(request);

            var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var updatedClient = await applicationManager.FindByClientIdAsync(client.Id);
            var name = await applicationManager.GetDisplayNameAsync(updatedClient!);
            Assert.Equal("NewName", name);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest("", "Test")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest(null!, "Test")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest("id", "")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest("id", null!)));
        }
    }
}
