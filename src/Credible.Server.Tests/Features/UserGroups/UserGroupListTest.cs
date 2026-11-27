using Credible.Server.Features.UserGroups;
using Credible.Shared.Models.UserGroups;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.UserGroups;

public class UserGroupListTest : FeatureTest<UserGroupList.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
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
        await Assert.That(response.TotalCount).IsEqualTo(3);

        var expected = new[]
        {
            new UserGroupListItem(user1.Uid, user1.Name),
            new UserGroupListItem(user2.Uid, user2.Name),
            new UserGroupListItem(user3.Uid, user3.Name),
        };
        await Assert.That(response.Items).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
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
        await Assert.That(response.TotalCount).IsEqualTo(4);
        await Assert
            .That(response.Items)
            .IsEquivalentTo(
                [new UserGroupListItem(group3.Uid, group3.Name), new UserGroupListItem(groupTest.Uid, groupTest.Name)],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UserGroupListRequest { PageIndex = -1 })
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UserGroupListRequest { PageSize = -1 })
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UserGroupListRequest { PageIndex = -1, PageSize = -1 })
        );
    }
}
