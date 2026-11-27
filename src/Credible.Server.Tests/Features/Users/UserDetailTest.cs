using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.Users;

public class UserDetailTest : FeatureTest<UserDetail.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task GetUserDetail()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var group = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("group", null));
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@detail", false, [group.Uid]));

        var request = new UserDetailRequest(user.Uid);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Uid).IsEqualTo(user.Uid);
        await Assert.That(response.Email).IsEqualTo("user@detail");
        await Assert.That(response.Groups).Contains(group.Uid);
    }

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UserDetailRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new UserDetailRequest(Guid.Empty)));
    }
}
