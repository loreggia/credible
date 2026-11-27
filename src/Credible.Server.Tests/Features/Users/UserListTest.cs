using Credible.Server.Features.Users;
using Credible.Shared.Models.Users;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Users;

public class UserListTest : FeatureTest<UserList.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task GetList_Filtered()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user3 = await createUserHandler.HandleAsync(new CreateUserRequest("user3@localhost", false, null));
        var user2 = await createUserHandler.HandleAsync(new CreateUserRequest("user2@localhost", false, null));
        var user1 = await createUserHandler.HandleAsync(new CreateUserRequest("user1@localhost", false, null));
        var user4 = await createUserHandler.HandleAsync(new CreateUserRequest("test@localhost", false, null));

        var request = new UserListRequest { Filter = "user" };
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.TotalCount).IsEqualTo(3);
        Assert.NotNull(response.Items);
        await Assert.That(response.Items).Contains(x => x.Uid == user1.Uid);
        await Assert.That(response.Items).Contains(x => x.Uid == user2.Uid);
        await Assert.That(response.Items).Contains(x => x.Uid == user3.Uid);
        await Assert.That(response.Items).DoesNotContain(x => x.Uid == user4.Uid);
    }

    [Test]
    public async Task GetList_Paged()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        await createUserHandler.HandleAsync(new CreateUserRequest("test@localhost", false, null));
        var user3 = await createUserHandler.HandleAsync(new CreateUserRequest("user3@localhost", false, null));
        await createUserHandler.HandleAsync(new CreateUserRequest("user1@localhost", false, null));
        var user2 = await createUserHandler.HandleAsync(new CreateUserRequest("user2@localhost", false, null));

        var request = new UserListRequest { PageSize = 2, PageIndex = 1 };
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.TotalCount).IsEqualTo(4);
        await Assert
            .That(response.Items)
            .IsEquivalentTo(
                [new UserListItem(user2.Uid, user2.Email, false), new UserListItem(user3.Uid, user3.Email, false)],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UserListRequest { PageIndex = -1 })
        );
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserListRequest { PageSize = -1 }));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UserListRequest { PageIndex = -1, PageSize = -1 })
        );
    }
}
