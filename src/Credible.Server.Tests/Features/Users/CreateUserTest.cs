using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Users;

public class CreateUserTest : FeatureTest<CreateUser.Handler>
{
    [Test]
    public async Task CreateUser()
    {
        var request = new CreateUserRequest("test@localhost", false, null);

        var response = await Handler.HandleAsync(request);

        await Assert.That(response.Email).IsEqualTo("test@localhost");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);
        Assert.NotNull(response.Password);

        var entity = await DbContext.Users.FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Email).IsEqualTo("test@localhost");
        await Assert.That(entity.UserName).IsEqualTo(entity.Email);
        Assert.NotNull(entity.PasswordHash);
    }

    [Test]
    public async Task CreateUser_WithGroup()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var userGroup = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Testgroup", null));
        var request = new CreateUserRequest("asdf@localhost", false, [userGroup.Uid]);

        var response = await Handler.HandleAsync(request);

        await Assert.That(response.Email).IsEqualTo("asdf@localhost");

        var entity = await DbContext.Users.Include(u => u.Groups).FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Email).IsEqualTo("asdf@localhost");
        await Assert.That(entity.UserName).IsEqualTo(entity.Email);
        Assert.NotNull(entity.PasswordHash);
        await Assert.That(entity.Groups).Contains(g => g.Uid == userGroup.Uid);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateUserRequest("", false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateUserRequest(null!, false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateUserRequest("email", false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateUserRequest("email@", false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateUserRequest("@email", false, null))
        );
    }
}
