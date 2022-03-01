using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.UserGroups
{
    public class DeleteUserGroupTest : FeatureTest
    {
        public DeleteUserGroupTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task DeleteUserGroup_DeletesData()
        {
            var user = await SendAsync(new CreateUserRequest("user@domain", null));
            var userGroup = await SendAsync(new CreateUserGroupRequest("Group", new[] { user.Uid }));

            var entity = await DbContext.UserGroups.FindByUidAsync(userGroup.Uid);
            Assert.NotNull(entity);

            var request = new DeleteUserGroupRequest(userGroup.Uid);
            await SendAsync(request);

            entity = await DbContext.UserGroups.FindByUidAsync(userGroup.Uid);
            Assert.Null(entity);
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new DeleteUserGroupRequest(Guid.NewGuid())));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task Validate()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new DeleteUserRequest(Guid.Empty)));
        }
    }
}
