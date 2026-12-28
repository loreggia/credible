using System.Globalization;

namespace Credible.Shared.Models.Secrets;

public static class SecretExpiryExtensions
{
    /// <summary>
    /// Days until the expiry, rounded up: a value that expires in 5 days and 2 hours expires in 6 days.
    /// </summary>
    /// <param name="expiry">The expiry.</param>
    /// <param name="now">The current time.</param>
    public static int DaysLeft(this SecretExpiry expiry, DateTimeOffset now) =>
        Math.Max(0, (int)Math.Ceiling((expiry.ExpiresAt - now).TotalDays));

    /// <summary>
    /// Describes the expiry, e.g. <c>expires in 6 days</c> or <c>expired on 2026-11-20</c>.
    /// </summary>
    /// <param name="expiry">The expiry.</param>
    /// <param name="now">The current time.</param>
    public static string Describe(this SecretExpiry expiry, DateTimeOffset now)
    {
        if (expiry.IsExpired || expiry.ExpiresAt <= now)
        {
            return string.Create(CultureInfo.InvariantCulture, $"expired on {expiry.ExpiresAt:yyyy-MM-dd}");
        }

        return expiry.DaysLeft(now) switch
        {
            1 => "expires in 1 day",
            var days => $"expires in {days} days",
        };
    }
}
