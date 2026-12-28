using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Pages.Secrets.Models;

public static class SecretExpiryText
{
    /// <summary>
    /// The expiry as a label, e.g. "Expires in 6 days" or "Expired on 11/20/2026".
    /// </summary>
    /// <param name="expiry">The expiry.</param>
    public static string Of(SecretExpiry expiry)
    {
        var now = DateTimeOffset.UtcNow;
        if (IsExpired(expiry, now))
        {
            return string.Format(CultureInfo.CurrentCulture, SecretsTexts.ExpiredOn, Date(expiry));
        }

        return expiry.DaysLeft(now) switch
        {
            1 => SecretsTexts.ExpiresInOneDay,
            var days => string.Format(CultureInfo.CurrentCulture, SecretsTexts.ExpiresInDays, days),
        };
    }

    /// <summary>
    /// The expiry of an environment's value as a sentence, e.g. "Production value expires in 6 days" or "Default value
    /// expired on 11/20/2026".
    /// </summary>
    /// <param name="expiry">The environment's expiry.</param>
    public static string Of(EnvironmentExpiry expiry)
    {
        var now = DateTimeOffset.UtcNow;
        var name = expiry.EnvironmentName ?? CommonTexts.DefaultEnvironment;
        if (IsExpired(expiry.Expiry, now))
        {
            return string.Format(CultureInfo.CurrentCulture, SecretsTexts.OtherExpired, name, Date(expiry.Expiry));
        }

        return expiry.Expiry.DaysLeft(now) switch
        {
            1 => string.Format(CultureInfo.CurrentCulture, SecretsTexts.OtherExpiresInOneDay, name),
            var days => string.Format(CultureInfo.CurrentCulture, SecretsTexts.OtherExpiresInDays, name, days),
        };
    }

    /// <summary>
    /// The expiry with its date, e.g. "Expires in 6 days, on 11/20/2026.", for a value that hasn't expired.
    /// </summary>
    /// <param name="expiry">The expiry.</param>
    public static string Note(SecretExpiry expiry)
    {
        var date = Date(expiry);
        return expiry.DaysLeft(DateTimeOffset.UtcNow) switch
        {
            1 => string.Format(CultureInfo.CurrentCulture, SecretsTexts.ExpiresInOneDayNote, date),
            var days => string.Format(CultureInfo.CurrentCulture, SecretsTexts.ExpiresInDaysNote, days, date),
        };
    }

    private static string Date(SecretExpiry expiry) =>
        expiry.ExpiresAt.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    private static bool IsExpired(SecretExpiry expiry, DateTimeOffset now) =>
        expiry.IsExpired || expiry.ExpiresAt <= now;
}
