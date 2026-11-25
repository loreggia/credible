using Credible.Server.DataAccess;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Users;

public class UpdateUserTest : FeatureTest<UpdateUser.Handler>
{
    private readonly TestEmailSender _emailSender;

    public UpdateUserTest()
    {
        _emailSender = new TestEmailSender();
    }

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new UpdateUserRequest(Guid.NewGuid(), "test@email", false, null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task UpdateUser()
    {
        var createUserHandler = ServiceProvider.GetRequiredService<CreateUser.Handler>();
        var user = await createUserHandler.HandleAsync(new CreateUserRequest("user@localhost", false, null));
        var createUserGroupHandler = ServiceProvider.GetRequiredService<CreateUserGroup.Handler>();
        var userGroup = await createUserGroupHandler.HandleAsync(new CreateUserGroupRequest("Usergroup", null));

        _emailSender.EmailRecipients.Clear();

        var request = new UpdateUserRequest(user.Uid, "new@email", false, [userGroup.Uid]);
        await Handler.HandleAsync(request);

        var entity = await DbContext.Users.Include(u => u.Groups).FindByUidAsync(user.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Email).IsEqualTo("new@email");
        await Assert.That(entity.UserName).IsEqualTo("new@email");
        await Assert.That(entity.Groups).Contains(x => x.Uid == userGroup.Uid);
        await Assert.That(_emailSender.EmailRecipients).Contains("new@email");
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserRequest(Guid.Empty, "test@email", false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserRequest(Guid.NewGuid(), "email", false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserRequest(Guid.NewGuid(), "@email", false, null))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateUserRequest(Guid.NewGuid(), "email@", false, null))
        );
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        services.AddSingleton<LinkGenerator, TestLinkGenerator>();
        base.ConfigureServices(services, config);
        services.AddTransient<IEmailSender>(_ => _emailSender);
    }

    private class TestEmailSender : IEmailSender
    {
        public List<string> EmailRecipients { get; } = [];

        public Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            EmailRecipients.Add(email);
            return Task.CompletedTask;
        }
    }
}
