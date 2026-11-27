using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;

namespace Credible.Server.Tests.Features.UserGroups;

public class UserGroupDetailTest : FeatureTest<UserGroupDetail.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task GetUserGroupDetail()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@detail", false, null));
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var group = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("group", [user.Uid]));

        var request = new UserGroupDetailRequest(group.Uid);
        var response = await Handler.HandleAsync(request);

        Assert.NotNull(response);
        await Assert.That(response.Uid).IsEqualTo(group.Uid);
        await Assert.That(response.Name).IsEqualTo("group");
        await Assert.That(response.Users).Contains(user.Uid);
    }

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new UserGroupDetailRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UserGroupDetailRequest(Guid.Empty))
        );
    }
}
