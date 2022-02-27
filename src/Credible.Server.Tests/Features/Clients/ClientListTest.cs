using Credible.Shared.Models.Clients;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Clients
{
    public class ClientListTest : FeatureTest
    {
        public ClientListTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task Validate()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ClientListRequest { PageSize = -1 }));
        }
    }
}
