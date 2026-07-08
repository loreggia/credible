using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Users;

public class UserDetailTest : FeatureTest<UserDetail.Handler>
{
    public UserDetailTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task GetUserDetail()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var group = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("group", null));
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@detail", false, [group.Uid]));

        var request = new UserDetailRequest(user.Uid);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal(user.Uid, response.Uid);
        Assert.Equal("user@detail", response.Email);
        Assert.Contains(group.Uid, response.Groups);
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UserDetailRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserDetailRequest(Guid.Empty)));
    }
}
