using System.Globalization;
using Credible.Server.Services;
using Credible.Server.Tests.Features;

namespace Credible.Server.Tests.Services;

/// <summary>
/// The account mails are in the account's language, else in that of the page the user asked for the mail on, else in the
/// default language.
/// </summary>
public class IdentityEmailServiceTest : FeatureTest
{
    private const string English = "Confirm your email address";
    private const string German = "Bestätigen Sie Ihre E-Mail-Adresse";

    [Test]
    [Arguments("en", "de-CH", true, English)]
    [Arguments("de", "en-US", true, German)]
    [Arguments("de", "en-US", false, German)]
    [Arguments(null, "de-CH", true, German)]
    // an administrator's language isn't the user's
    [Arguments(null, "de-CH", false, English)]
    public async Task Mail_IsInTheUsersLanguage(
        string? accountLanguage,
        string requestCulture,
        bool isOwnRequest,
        string subject
    )
    {
        var user = await EnsureUserAsync();
        user.Language = accountLanguage;
        user.SecurityStamp = Guid.NewGuid().ToString();
        await DbContext.SaveChangesAsync();
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(requestCulture);

        await ServiceProvider
            .GetRequiredService<IIdentityEmailService>()
            .SendEmailConfirmationAsync(user, isOwnRequest);

        await Assert.That(EmailSender.Messages.Single().Message.Subject).IsEqualTo(subject);
    }

    /// <summary>
    /// Users ask for a password reset and an email change themselves; the mail to set a password is caused by an
    /// administrator.
    /// </summary>
    [Test]
    public async Task Mails_WithoutAnAccountLanguage_AreInThePagesLanguageIfTheUserAskedForThem()
    {
        var user = await EnsureUserAsync();
        user.SecurityStamp = Guid.NewGuid().ToString();
        await DbContext.SaveChangesAsync();
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-CH");
        var service = ServiceProvider.GetRequiredService<IIdentityEmailService>();

        await service.SendPasswordResetAsync(user);
        await service.SendEmailChangeConfirmationAsync(user, "new@example.com");
        await service.TrySendSetPasswordMessageAsync(user, isNewAccount: true);

        await Assert.That(EmailSender.Messages.Select(m => m.Language)).IsEquivalentTo(["de", "de", null]);
    }
}
