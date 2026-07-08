using Credible.Server.Features.Users;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Users;

public class UserListTest : FeatureTest<UserList.Handler>
{
    public UserListTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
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
        Assert.Equal(3, response.TotalCount);
        Assert.NotNull(response.Items);
        Assert.Contains(response.Items, x => x.Uid == user1.Uid);
        Assert.Contains(response.Items, x => x.Uid == user2.Uid);
        Assert.Contains(response.Items, x => x.Uid == user3.Uid);
        Assert.DoesNotContain(response.Items, x => x.Uid == user4.Uid);
    }

    [Fact]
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
        Assert.Equal(4, response.TotalCount);
        Assert.Equal([
            new UserListItem(user2.Uid, user2.Email, false),
            new UserListItem(user3.Uid, user3.Email, false)
        ], response.Items);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserListRequest { PageIndex = -1 }));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserListRequest { PageSize = -1 }));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserListRequest { PageIndex = -1, PageSize = -1 }));
    }
}
