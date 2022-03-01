using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.Users
{
    public class DeleteUserTest : FeatureTest
    {
        public DeleteUserTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task DeleteUser_DeletesData()
        {
            var userGroup = await SendAsync(new CreateUserGroupRequest("Group", null));
            var user = await SendAsync(new CreateUserRequest("user@domain", new[] { userGroup.Uid }));

            var entity = await DbContext.Users.FindByUidAsync(user.Uid);
            Assert.NotNull(entity);

            var request = new DeleteUserRequest(user.Uid);
            await SendAsync(request);

            entity = await DbContext.Users.FindByUidAsync(user.Uid);
            Assert.Null(entity);
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteUserRequest(Guid.NewGuid())));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task Validate()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteUserRequest(Guid.Empty)));
        }
    }
}
