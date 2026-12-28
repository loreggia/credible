using System.Globalization;
using Credible.Shared.Models.Secrets;

namespace Credible.Shared.Tests.Models;

public class SecretExpiryExtensionsTest
{
    [Test]
    public async Task Describe_DoesNotUseTheCulturesCalendar()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
        var now = new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);

        var description = new SecretExpiry(now.AddDays(-1), true, false).Describe(now);

        await Assert.That(description).IsEqualTo("expired on 2026-12-26");
    }
}
