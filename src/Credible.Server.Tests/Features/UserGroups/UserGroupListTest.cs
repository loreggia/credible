using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using FluentValidation;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Features.UserGroups
{
    public class UserGroupListTest : FeatureTest
    {
        public UserGroupListTest(ITestOutputHelper testOutputHelper)
            : base(testOutputHelper)
        {
        }

        [Fact]
        public async Task GetList_Filtered()
        {
            var user3 = await SendAsync(new CreateUserGroupRequest("Group3", null));
            var user2 = await SendAsync(new CreateUserGroupRequest("Group2", null));
            var user1 = await SendAsync(new CreateUserGroupRequest("Group1", null));
            await SendAsync(new CreateUserGroupRequest("test1", null));
            await SendAsync(new CreateUserGroupRequest("test2", null));

            var request = new UserGroupListRequest { Filter = "group" };
            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal(3, response.TotalCount);

            var expected = new[]
            {
                new UserGroupListItem(user1.Uid, user1.Name),
                new UserGroupListItem(user2.Uid, user2.Name),
                new UserGroupListItem(user3.Uid, user3.Name)
            };
            Assert.Equal(expected, response.Items);
        }

        [Fact]
        public async Task GetList_Paged()
        {
            var groupTest = await SendAsync(new CreateUserGroupRequest("test", null));
            var group3 = await SendAsync(new CreateUserGroupRequest("Group3", null));
            await SendAsync(new CreateUserGroupRequest("Group1", null));
            await SendAsync(new CreateUserGroupRequest("Group2", null));

            var request = new UserGroupListRequest { PageSize = 2, PageIndex = 1 };
            var response = await SendAsync(request);

            Assert.NotNull(response);
            Assert.Equal(4, response.TotalCount);
            Assert.Equal(new[]
            {
                new UserGroupListItem(group3.Uid, group3.Name),
                new UserGroupListItem(groupTest.Uid, groupTest.Name)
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
