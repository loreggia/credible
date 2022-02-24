using Credible.Shared.Models.Clients;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Clients
{
    public class CreateClientTest : FeatureTest
    {
        public CreateClientTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task CreateClient()
        {
            var request = new CreateClientRequest("Test");

            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal("Test", response.Name);
            Assert.NotEmpty(response.ClientId);
            Assert.NotEmpty(response.ClientSecret);

            var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var clientApplication = await applicationManager.FindByClientIdAsync(response.ClientId);
            Assert.NotNull(clientApplication);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateClientRequest("")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateClientRequest(null!)));
        }
    }
}
