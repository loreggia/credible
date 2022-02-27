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
        public async Task GetList_Paged_Filtered()
        {
            var client1 = await SendAsync(new CreateClientRequest("Test 3"));
            var client2 = await SendAsync(new CreateClientRequest("Test 1"));
            var client3 = await SendAsync(new CreateClientRequest("Test 2"));
            var client4 = await SendAsync(new CreateClientRequest("ASDF"));

            var request = new ClientListRequest { PageSize = 2, PageIndex = 0, Filter = "test" };
            var response = await SendAsync(request);

            Assert.Equal(3, response.TotalCount);

            var expected = new[]
            {
                new ClientListItem(client2.Id, client2.Name),
                new ClientListItem(client3.Id, client3.Name)
            };
            Assert.Equal(expected, response.Items);

            request = new ClientListRequest { PageSize = 2, PageIndex = 1 };
            response = await SendAsync(request);

            Assert.Equal(4, response.TotalCount);
            expected = new[]
            {
                new ClientListItem(client3.Id, client3.Name),
                new ClientListItem(client1.Id, client1.Name)
            };
            Assert.Equal(expected, response.Items);
        }

        [Fact]
        public async Task Validate()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ClientListRequest { PageSize = -1 }));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new ClientListRequest { PageIndex = -1 }));
        }
    }
}
