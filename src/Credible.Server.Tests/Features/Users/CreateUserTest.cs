using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.UserGroups;
using Credible.Server.Features.Users;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Users;

public class CreateUserTest : FeatureTest<CreateUser.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task CreateUser()
    {
        var request = new CreateUserRequest("test@localhost", false, null);

        var response = await Handler.HandleAsync(request);

        await Assert.That(response.Email).IsEqualTo("test@localhost");
        await Assert.That(response.Uid).IsNotEqualTo(Guid.Empty);

        var entity = await DbContext.Users.FindByUidAsync(response.Uid);
        Assert.NotNull(entity);
        await Assert.That(entity.Email).IsEqualTo("test@localhost");
        await Assert.That(entity.UserName).IsEqualTo(entity.Email);
    }

    [Test]
    public async Task CreateUser_ConfirmsTheEmailAndSendsTheSetPasswordMail()
    {
        var response = await Handler.HandleAsync(new CreateUserRequest("test@localhost", false, null));

        await Assert.That(response.SetPasswordMailSent).IsTrue();

        var entity = await DbContext.Users.FindByUidAsync(response.Uid);
        await Assert.That(entity!.EmailConfirmed).IsTrue();
        await Assert.That(entity.PasswordHash).IsNull();

        var message = EmailSender.Messages.Single();
        await Assert.That(message.Email).IsEqualTo("test@localhost");
        await Assert.That(message.Message.Subject).IsEqualTo("Set your password");
        await Assert.That(message.Message.Paragraphs.Single()).StartsWith("An administrator created");
        await Assert.That(message.Message.Action!.Label).IsEqualTo("Set password");
        await Assert.That(message.Message.Notes).Contains("The link works for 24 hours.");
    }

    [Test]
    public async Task CreatedUser_CanSignInAfterSettingThePassword()
    {
        var response = await Handler.HandleAsync(new CreateUserRequest("test@localhost", false, null));
        var userManager = ServiceProvider.GetRequiredService<UserManager<UserEntity>>();
        var user = await userManager.FindByEmailAsync("test@localhost");

        // what the reset password page does with the link's token
        var token = await userManager.GeneratePasswordResetTokenAsync(user!);
        var result = await userManager.ResetPasswordAsync(user!, token, "A-new-password1");

        await Assert.That(response.SetPasswordMailSent).IsTrue();
        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(await userManager.CheckPasswordAsync(user!, "A-new-password1")).IsTrue();
        var signInManager = ServiceProvider.GetRequiredService<SignInManager<UserEntity>>();
        await Assert.That(await signInManager.CanSignInAsync(user!)).IsTrue();
    }

    [Test]
    public async Task CreateUser_MailFails_CreatesTheUserAnyway()
    {
        EmailSender.Fail = true;

        var response = await Handler.HandleAsync(new CreateUserRequest("test@localhost", false, null));

        await Assert.That(response.SetPasswordMailSent).IsFalse();
        await Assert.That(await DbContext.Users.FindByUidAsync(response.Uid)).IsNotNull();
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
