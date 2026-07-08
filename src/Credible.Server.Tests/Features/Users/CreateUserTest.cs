using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Users;

public class CreateUserTest : FeatureTest<CreateUser.Handler>
{
    public CreateUserTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task CreateUser()
    {
        var request = new CreateUserRequest("test@localhost", false, null);

        var response = await Handler.HandleAsync(request);

        Assert.Equal("test@localhost", response.Email);
        Assert.NotEqual(Guid.Empty, response.Uid);
        Assert.NotNull(response.Password);

        var entity = await DbContext.Users.FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        Assert.Equal("test@localhost", entity.Email);
        Assert.Equal(entity.Email, entity.UserName);
        Assert.NotNull(entity.PasswordHash);
    }

    [Fact]
    public async Task CreateUser_WithGroup()
    {
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var userGroup = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Testgroup", null));
        var request = new CreateUserRequest("asdf@localhost", false, [userGroup.Uid]);

        var response = await Handler.HandleAsync(request);

        Assert.Equal("asdf@localhost", response.Email);

        var entity = await DbContext.Users.Include(u => u.Groups).FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        Assert.Equal("asdf@localhost", entity.Email);
        Assert.Equal(entity.Email, entity.UserName);
        Assert.NotNull(entity.PasswordHash);
        Assert.Contains(entity.Groups, g => g.Uid == userGroup.Uid);
    }

    [Fact]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserRequest("", false, null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserRequest(null!, false, null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserRequest("email", false, null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserRequest("email@", false, null)));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateUserRequest("@email", false, null)));
    }
}
