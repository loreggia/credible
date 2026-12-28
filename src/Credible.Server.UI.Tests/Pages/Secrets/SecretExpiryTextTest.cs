using System.Globalization;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class SecretExpiryTextTest
{
    [Test]
    [Arguments("en-US", 0.5, "Expires in 1 day", "Production value expires in 1 day")]
    [Arguments("en-US", 5.5, "Expires in 6 days", "Production value expires in 6 days")]
    [Arguments("de-DE", 0.5, "Läuft in 1 Tag ab", "Wert für Production läuft in 1 Tag ab")]
    [Arguments("de-DE", 5.5, "Läuft in 6 Tagen ab", "Wert für Production läuft in 6 Tagen ab")]
    public async Task Of_DescribesTheDaysLeft(string culture, double days, string expected, string expectedOther)
    {
        UseCulture(culture);
        var expiry = new SecretExpiry(DateTimeOffset.UtcNow.AddDays(days), false, true);

        await Assert.That(SecretExpiryText.Of(expiry)).IsEqualTo(expected);
        await Assert.That(SecretExpiryText.Of(new EnvironmentExpiry("Production", expiry))).IsEqualTo(expectedOther);
    }

    [Test]
    [Arguments("en-US", "Expired on 11/20/2025", "Default value expired on 11/20/2025")]
    [Arguments("de-DE", "Am 20.11.2025 abgelaufen", "Wert für Standard am 20.11.2025 abgelaufen")]
    public async Task Of_Expired_HasTheDate(string culture, string expected, string expectedOther)
    {
        UseCulture(culture);
        var expiry = new SecretExpiry(new DateTime(2025, 11, 20, 12, 0, 0, DateTimeKind.Local), true, false);

        await Assert.That(SecretExpiryText.Of(expiry)).IsEqualTo(expected);
        await Assert.That(SecretExpiryText.Of(new EnvironmentExpiry(null, expiry))).IsEqualTo(expectedOther);
    }

    private static void UseCulture(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
    }
}
