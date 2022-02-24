using Credible.Shared.Models.Clients;
using FluentValidation;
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
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteClientRequest("")));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteClientRequest(null!)));
        }
    }
}
