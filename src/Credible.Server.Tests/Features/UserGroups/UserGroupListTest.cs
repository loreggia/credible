using Credible.Server.Features.UserGroups;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.UserGroups;

public class UserGroupListTest : FeatureTest<UserGroupList.Handler>
{
    public UserGroupListTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task GetList_Filtered()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var user3 = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group3", null));
        var user2 = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group2", null));
        var user1 = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group1", null));
        await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("test1", null));
        await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("test2", null));

        var request = new UserGroupListRequest { Filter = "group" };
        var response = await Handler.HandleAsync(request);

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
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var groupTest = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("test", null));
        var group3 = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group3", null));
        await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group1", null));
        await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Group2", null));

        var request = new UserGroupListRequest { PageSize = 2, PageIndex = 1 };
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal(4, response.TotalCount);
        Assert.Equal([
            new UserGroupListItem(group3.Uid, group3.Name),
            new UserGroupListItem(groupTest.Uid, groupTest.Name)
        ], response.Items);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserGroupListRequest { PageIndex = -1 }));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserGroupListRequest { PageSize = -1 }));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserGroupListRequest { PageIndex = -1, PageSize = -1 }));
    }
}
