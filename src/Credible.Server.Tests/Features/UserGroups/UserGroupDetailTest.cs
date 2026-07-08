using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.UserGroups;

public class UserGroupDetailTest : FeatureTest<UserGroupDetail.Handler>
{
    public UserGroupDetailTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task GetUserGroupDetail()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@detail", false, null));
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var group = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("group", [user.Uid]));

        var request = new UserGroupDetailRequest(group.Uid);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        Assert.Equal(group.Uid, response.Uid);
        Assert.Equal("group", response.Name);
        Assert.Contains(user.Uid, response.Users);
    }

    [Fact]
    public async Task NonExisting()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UserGroupDetailRequest(Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserGroupDetailRequest(Guid.Empty)));
    }
}
