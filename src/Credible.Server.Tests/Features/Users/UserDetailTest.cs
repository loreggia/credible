using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Users
{
    public class UserDetailTest : FeatureTest
    {
        public UserDetailTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task GetUserDetail()
        {
            var group = await SendAsync(new CreateUserGroupRequest("group", null));
            var user = await SendAsync(new CreateUserRequest("user@detail", new[] { group.Uid }));

            var request = new UserDetailRequest(user.Uid);
            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal(user.Uid, response.Uid);
            Assert.Equal("user@detail", response.Email);
            Assert.Contains(group.Uid, response.Groups);
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UserDetailRequest(Guid.NewGuid())));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UserDetailRequest(Guid.Empty)));
        }
    }
}
