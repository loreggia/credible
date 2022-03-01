using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Users
{
    public class UserListTest : FeatureTest
    {
        public UserListTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task GetList_Filtered()
        {
            var user3 = await SendAsync(new CreateUserRequest("user3@localhost", null));
            var user2 = await SendAsync(new CreateUserRequest("user2@localhost", null));
            var user1 = await SendAsync(new CreateUserRequest("user1@localhost", null));
            var user4 = await SendAsync(new CreateUserRequest("test@localhost", null));

            var request = new UserListRequest { Filter = "user" };
            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal(3, response.TotalCount);
            Assert.NotNull(response.Items);
            Assert.Contains(response.Items, x => x.Uid == user1.Uid);
            Assert.Contains(response.Items, x => x.Uid == user2.Uid);
            Assert.Contains(response.Items, x => x.Uid == user3.Uid);
            Assert.DoesNotContain(response.Items, x => x.Uid == user4.Uid);
        }

        [Fact]
        public async Task GetList_Paged()
        {
            await SendAsync(new CreateUserRequest("test@localhost", null));
            var user3 = await SendAsync(new CreateUserRequest("user3@localhost", null));
            await SendAsync(new CreateUserRequest("user1@localhost", null));
            var user2 = await SendAsync(new CreateUserRequest("user2@localhost", null));

            var request = new UserListRequest { PageSize = 2, PageIndex = 1 };
            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal(4, response.TotalCount);
            Assert.Equal(new[]
            {
                new UserListItem(user2.Uid, user2.Email),
                new UserListItem(user3.Uid, user3.Email)
            }, response.Items);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UserListRequest { PageIndex = -1 }));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UserListRequest { PageSize = -1 }));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UserListRequest { PageIndex = -1, PageSize = -1 }));
        }
    }
}
