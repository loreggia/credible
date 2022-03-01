using System.Net;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.UserGroups
{
    public class UpdateUserGroupTest : FeatureTest
    {
        public UpdateUserGroupTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task NonExisting()
        {
            var ex = await Assert.ThrowsAsync<ApiException>(() => SendAsync(new UpdateUserGroupRequest(Guid.NewGuid(), "Test", null)));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }

        [Fact]
        public async Task UpdateUserGroup()
        {
            var userGroup = await SendAsync(new CreateUserGroupRequest("Usergroup", null));
            var user = await SendAsync(new CreateUserRequest("user@localhost", null));

            var request = new UpdateUserGroupRequest(userGroup.Uid, "Newname", new[] { user.Uid });
            await SendAsync(request);

            var entity = await DbContext.UserGroups.Include(g => g.Users).FindByUidAsync(userGroup.Uid);
            Assert.NotNull(entity);
            Assert.Equal("Newname", entity!.Name);
            Assert.Contains(entity.Users, x => x.Uid == user.Uid);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.Empty, "test", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.NewGuid(), "", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new UpdateUserRequest(Guid.NewGuid(), null!, null)));
        }
    }
}
