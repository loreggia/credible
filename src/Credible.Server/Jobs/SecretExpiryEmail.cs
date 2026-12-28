using System.Globalization;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Resources;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Jobs;

/// <summary>
/// The content of the expiry mails, sent by <see cref="SecretExpiryNotificationJob"/> and shown by the mail previews
/// (<see cref="EmailPreviews"/>).
/// </summary>
public static class SecretExpiryEmail
{
    /// <summary>
    /// The mail that a secret value expires soon or has expired.
    /// </summary>
    /// <param name="path">The secret's path, e.g. <c>Apps/Db</c>.</param>
    /// <param name="environment">The environment of the override, or null for the default value.</param>
    /// <param name="expiry">The value's expiry.</param>
    /// <param name="now">The current time.</param>
    /// <param name="blockExpired">Whether expired values are refused (<see cref="Features.Secrets.SecretExpiries.BlockExpired"/>).</param>
    /// <param name="url">The secret in the UI, or null to leave out the button.</param>
    /// <param name="toConfiguredRecipients">
    /// Whether the mail goes to the configured recipients, else to the users with Write on the folder.
    /// </param>
    public static EmailMessage Create(
        string path,
        string? environment,
        SecretExpiry expiry,
        DateTimeOffset now,
        bool blockExpired,
        string? url,
        bool toConfiguredRecipients
    )
    {
        var name = environment == null ? path : $"{path} ({environment})";
        var expired = expiry.ExpiresAt <= now;
        var consequence = (expired, blockExpired) switch
        {
            (true, true) => EmailTexts.ExpiredBlocked,
            (true, false) => EmailTexts.ExpiredWarned,
            (false, true) => EmailTexts.ExpiringBlocked,
            (false, false) => EmailTexts.ExpiringWarned,
        };

        // the date, or the days left
        var date = expiry.ExpiresAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var daysLeft = expiry.DaysLeft(now);
        var (subject, heading, text, when) = (expired, daysLeft) switch
        {
            (true, _) => (EmailTexts.ExpiredSubject, EmailTexts.ExpiredHeading, EmailTexts.ExpiredText, date),
            (false, 1) => (
                EmailTexts.ExpiresInOneDaySubject,
                EmailTexts.ExpiresInOneDayHeading,
                EmailTexts.ExpiresInOneDayText,
                (object)daysLeft
            ),
            (false, _) => (
                EmailTexts.ExpiresInDaysSubject,
                EmailTexts.ExpiresInDaysHeading,
                EmailTexts.ExpiresInDaysText,
                daysLeft
            ),
        };

        return new EmailMessage(
            string.Format(CultureInfo.CurrentCulture, subject, name, when),
            string.Format(CultureInfo.CurrentCulture, heading, when)
        )
        {
            Paragraphs =
            [
                $"{string.Format(CultureInfo.CurrentCulture, text, name, when)} {consequence}",
                EmailTexts.ExpiryWhatToDo,
            ],
            Details =
            [
                new EmailDetail(EmailTexts.Secret, path),
                new EmailDetail(EmailTexts.Environment, environment ?? EmailTexts.AllEnvironments),
                new EmailDetail(
                    expired ? EmailTexts.Expired : EmailTexts.Expires,
                    string.Create(CultureInfo.InvariantCulture, $"{expiry.ExpiresAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC")
                ),
            ],
            Action = url == null ? null : new EmailAction(EmailTexts.ExpiryAction, url),
            Notes = [toConfiguredRecipients ? EmailTexts.ExpiryReasonRecipient : EmailTexts.ExpiryReasonWriter],
        };
    }
}
