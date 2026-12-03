using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Users;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Tests.Features.Users;

public class ResetUserPasswordTest : FeatureTest<ResetUserPassword.Handler>
{
    protected override bool UseAdminByDefault => true;

    private UserManager<UserEntity> UserManager => ServiceProvider.GetRequiredService<UserManager<UserEntity>>();

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new ResetUserPasswordRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ResetPassword_SendsTheSetPasswordMail()
    {
        var user = await CreateUserAsync();
        EmailSender.Messages.Clear();

        var response = await Handler.HandleAsync(new ResetUserPasswordRequest(user.Uid));

        await Assert.That(response.Uid).IsEqualTo(user.Uid);
        await Assert.That(response.SetPasswordMailSent).IsTrue();
        await Assert.That(response.Password).IsNull();
        await Assert.That(EmailSender.Messages.Single().Email).IsEqualTo("password@test");
        await Assert
            .That(EmailSender.Messages.Single().Message.Paragraphs.Single())
            .StartsWith("An administrator reset");
    }

    [Test]
    public async Task ResetPassword_MailFails_ReportsIt()
    {
        var user = await CreateUserAsync();
        EmailSender.Fail = true;

        var response = await Handler.HandleAsync(new ResetUserPasswordRequest(user.Uid));

        await Assert.That(response.SetPasswordMailSent).IsFalse();
        await Assert.That(response.Password).IsNull();
    }

    [Test]
    public async Task ResetPassword_GeneratePassword_ReturnsAWorkingPassword()
    {
        var user = await CreateUserAsync();
        EmailSender.Messages.Clear();

        var response = await Handler.HandleAsync(new ResetUserPasswordRequest(user.Uid, GeneratePassword: true));

        await Assert.That(response.Password).IsNotNull().And.IsNotEmpty();
        await Assert.That(response.SetPasswordMailSent).IsFalse();
        await Assert.That(EmailSender.Messages).IsEmpty();
        var entity = await UserManager.FindByEmailAsync("password@test");
        await Assert.That(await UserManager.CheckPasswordAsync(entity!, response.Password!)).IsTrue();
    }

    [Test]
    public async Task UnconfirmedUser_CanSignInAfterTheReset()
    {
        // like the users created by an administrator before their address was confirmed on creation
        var entity = new UserEntity { Email = "old@test", UserName = "old@test" };
        await UserManager.CreateAsync(entity, Guid.NewGuid().ToString());
        var signInManager = ServiceProvider.GetRequiredService<SignInManager<UserEntity>>();
        await Assert.That(await signInManager.CanSignInAsync(entity)).IsFalse();

        var response = await Handler.HandleAsync(new ResetUserPasswordRequest(entity.Uid, GeneratePassword: true));

        var updated = await UserManager.FindByEmailAsync("old@test");
        await Assert.That(updated!.EmailConfirmed).IsTrue();
        await Assert.That(await signInManager.CanSignInAsync(updated)).IsTrue();
        await Assert.That(await UserManager.CheckPasswordAsync(updated, response.Password!)).IsTrue();
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new ResetUserPasswordRequest(Guid.Empty))
        );
    }

    private async Task<CreateUserResponse> CreateUserAsync() =>
        await ServiceProvider
            .GetRequiredService<CreateUser.Handler>()
            .HandleAsync(new CreateUserRequest("password@test", false, null));
}
