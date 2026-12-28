using System.Globalization;
using Credible.Server.Features.Account;
using Credible.Shared.Models.Account;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Account;

public class SetAccountLanguageTest : FeatureTest<SetAccountLanguage.Handler>
{
    [Test]
    public async Task SetsAndClearsTheLanguageOfTheCurrentUser()
    {
        var other = await EnsureUserAsync(Guid.NewGuid());
        var user = await EnsureUserAsync();

        await Handler.HandleAsync(new SetAccountLanguageRequest("de"));

        await Assert.That(await GetLanguageAsync(user.Uid)).IsEqualTo("de");
        await Assert.That(await GetLanguageAsync(other.Uid)).IsNull();

        await Handler.HandleAsync(new SetAccountLanguageRequest(null));

        await Assert.That(await GetLanguageAsync(user.Uid)).IsNull();
    }

    [Test]
    [Arguments("en-US", "This language is not supported.")]
    [Arguments("de-CH", "Diese Sprache wird nicht unterstützt.")]
    public async Task UnsupportedLanguage_IsRefusedInTheRequestsLanguage(string culture, string message)
    {
        await EnsureUserAsync();
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new SetAccountLanguageRequest("eo"))
        );

        await Assert.That(exception!.Errors.Single().ErrorMessage).IsEqualTo(message);
    }

    [Test]
    public async Task Client_IsForbidden()
    {
        UseClient();

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new SetAccountLanguageRequest("de"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    private Task<string?> GetLanguageAsync(Guid userUid) =>
        DbContext.Users.AsNoTracking().Where(u => u.Uid == userUid).Select(u => u.Language).SingleAsync();
}
