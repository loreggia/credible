using Credible.Shared.Models.Clients;
using FluentValidation;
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
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest("", "Test")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest(null!, "Test")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest("id", "")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateClientRequest("id", null!)));
        }
    }
}
