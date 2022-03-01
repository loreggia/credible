using Credible.Server.DataAccess;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.UserGroups
{
    public class CreateUserGroupTest : FeatureTest
    {
        public CreateUserGroupTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task CreateUserGroup()
        {
            var request = new CreateUserGroupRequest("test", null);

            var response = await SendAsync(request);

            Assert.Equal("test", response.Name);
            Assert.NotEqual(Guid.Empty, response.Uid);

            var entity = await DbContext.UserGroups.FindByUidAsync(response.Uid);
            Assert.NotNull(entity);
            Assert.Equal("test", entity!.Name);
        }

        [Fact]
        public async Task CreateUserGroup_WithUser()
        {
            var user = await SendAsync(new CreateUserRequest("test@user", null));
            var request = new CreateUserGroupRequest("asdf", new[] { user.Uid });

            var response = await SendAsync(request);

            Assert.Equal("asdf", response.Name);

            var entity = await DbContext.UserGroups.Include(u => u.Users).FindByUidAsync(response.Uid);
            Assert.NotNull(entity);
            Assert.Equal("asdf", entity!.Name);
            Assert.Contains(entity.Users, u => u.Uid == user.Uid);
        }

        [Fact]
        public async Task Validation()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest("", null)));
            await Assert.ThrowsAsync<ValidationException>(() => SendAsync(new CreateUserRequest(null!, null)));
        }
    }
}
