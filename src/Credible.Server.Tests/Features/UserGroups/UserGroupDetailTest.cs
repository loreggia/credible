using System.Net;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.UserGroups
{
    public class UserGroupDetailTest : FeatureTest
    {
        public UserGroupDetailTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task GetUserGroupDetail()
        {
            var user = await SendAsync(new CreateUserRequest("user@detail", null));
            var group = await SendAsync(new CreateUserGroupRequest("group", new[] { user.Uid }));

            var request = new UserGroupDetailRequest(group.Uid);
            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal(group.Uid, response.Uid);
            Assert.Equal("group", response.Name);
            Assert.Contains(user.Uid, response.Users);
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UserGroupDetailRequest(Guid.NewGuid())));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UserGroupDetailRequest(Guid.Empty)));
        }
    }
}
