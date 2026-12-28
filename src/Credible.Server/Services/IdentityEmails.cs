using System.Globalization;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Resources;

namespace Credible.Server.Services;

/// <summary>
/// The content of the account mails, sent by <see cref="IdentityEmailService"/> and shown by the mail previews
/// (<see cref="EmailPreviews"/>).
/// </summary>
public static class IdentityEmails
{
    /// <summary>
    /// The mail with the link to confirm an email address.
    /// </summary>
    /// <param name="email">The address to confirm.</param>
    /// <param name="url">The confirmation link.</param>
    /// <param name="linkLifetime">How long the link works.</param>
    public static EmailMessage EmailConfirmation(string email, string url, TimeSpan linkLifetime) =>
        new(EmailTexts.ConfirmEmailTitle, EmailTexts.ConfirmEmailTitle)
        {
            Paragraphs = [string.Format(CultureInfo.CurrentCulture, EmailTexts.ConfirmEmailText, email)],
            Action = new EmailAction(EmailTexts.ConfirmEmailAction, url),
            Notes = [LinkLifetimeNote(linkLifetime), EmailTexts.ConfirmEmailUnexpected],
        };

    /// <summary>
    /// The mail to the new address with the link that changes the account's address to it.
    /// </summary>
    /// <param name="currentEmail">The current address, or null if the account has none.</param>
    /// <param name="newEmail">The new address.</param>
    /// <param name="url">The confirmation link.</param>
    /// <param name="linkLifetime">How long the link works.</param>
    public static EmailMessage EmailChangeConfirmation(
        string? currentEmail,
        string newEmail,
        string url,
        TimeSpan linkLifetime
    ) =>
        new(EmailTexts.ConfirmNewEmailTitle, EmailTexts.ConfirmNewEmailTitle)
        {
            Paragraphs = [EmailTexts.ConfirmNewEmailText],
            Details =
                currentEmail == null
                    ? [new EmailDetail(EmailTexts.NewAddress, newEmail)]
                    :
                    [
                        new EmailDetail(EmailTexts.CurrentAddress, currentEmail),
                        new EmailDetail(EmailTexts.NewAddress, newEmail),
                    ],
            Action = new EmailAction(EmailTexts.ConfirmNewEmailAction, url),
            Notes = [LinkLifetimeNote(linkLifetime), EmailTexts.ConfirmNewEmailUnexpected],
        };

    /// <summary>
    /// The mail with the link to reset the password, after the user asked for it on the sign-in page.
    /// </summary>
    /// <param name="email">The account's address.</param>
    /// <param name="url">The reset link.</param>
    /// <param name="linkLifetime">How long the link works.</param>
    public static EmailMessage PasswordReset(string email, string url, TimeSpan linkLifetime) =>
        new(EmailTexts.ResetPasswordSubject, EmailTexts.ResetPasswordHeading)
        {
            Paragraphs = [string.Format(CultureInfo.CurrentCulture, EmailTexts.ResetPasswordText, email)],
            Action = new EmailAction(EmailTexts.ResetPasswordAction, url),
            Notes = [LinkLifetimeNote(linkLifetime), EmailTexts.ResetPasswordUnexpected],
        };

    /// <summary>
    /// The mail with the link to set a password, after an administrator created the account or reset its password.
    /// </summary>
    /// <param name="email">The account's address.</param>
    /// <param name="url">The link to set the password.</param>
    /// <param name="linkLifetime">How long the link works.</param>
    /// <param name="isNewAccount">Whether the account was just created, else its password was reset.</param>
    public static EmailMessage SetPassword(string email, string url, TimeSpan linkLifetime, bool isNewAccount) =>
        new(EmailTexts.SetPasswordSubject, EmailTexts.SetPasswordHeading)
        {
            Paragraphs =
            [
                string.Format(
                    CultureInfo.CurrentCulture,
                    isNewAccount ? EmailTexts.SetPasswordNewText : EmailTexts.SetPasswordResetText,
                    email
                ),
            ],
            Action = new EmailAction(EmailTexts.SetPasswordAction, url),
            Notes = [LinkLifetimeNote(linkLifetime), EmailTexts.SetPasswordExpired],
        };

    /// <summary>
    /// How long a link works, e.g. <c>The link works for 24 hours.</c>
    /// </summary>
    /// <param name="lifetime">The link's lifetime.</param>
    public static string LinkLifetimeNote(TimeSpan lifetime)
    {
        if (lifetime < TimeSpan.FromHours(1))
        {
            return Format(
                (int)Math.Round(lifetime.TotalMinutes),
                EmailTexts.LinkWorksForOneMinute,
                EmailTexts.LinkWorksForMinutes
            );
        }

        if (lifetime <= TimeSpan.FromHours(48) || lifetime.Hours != 0)
        {
            return Format(
                (int)Math.Round(lifetime.TotalHours),
                EmailTexts.LinkWorksForOneHour,
                EmailTexts.LinkWorksForHours
            );
        }

        // more than two
        return string.Format(CultureInfo.CurrentCulture, EmailTexts.LinkWorksForDays, (int)lifetime.TotalDays);
    }

    private static string Format(int count, string one, string many) =>
        count == 1 ? one : string.Format(CultureInfo.CurrentCulture, many, count);
}
