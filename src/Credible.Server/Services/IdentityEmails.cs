using Credible.Server.Infrastructure.Email;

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
        new("Confirm your email address", "Confirm your email address")
        {
            Paragraphs = [$"Confirm that {email} is your address to finish setting up your Credible account."],
            Action = new EmailAction("Confirm email address", url),
            Notes = [LinkLifetimeNote(linkLifetime), "If you didn't expect this mail, you can ignore it."],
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
        new("Confirm your new email address", "Confirm your new email address")
        {
            Paragraphs =
            [
                "You asked to change the email address of your Credible account. Confirm the new address to "
                    + "finish the change: until then, your current address stays in use.",
            ],
            Details =
                currentEmail == null
                    ? [new EmailDetail("New address", newEmail)]
                    : [new EmailDetail("Current address", currentEmail), new EmailDetail("New address", newEmail)],
            Action = new EmailAction("Confirm new address", url),
            Notes =
            [
                LinkLifetimeNote(linkLifetime),
                "If you didn't ask for this, you can ignore this mail: your address stays the same.",
            ],
        };

    /// <summary>
    /// The mail with the link to reset the password, after the user asked for it on the sign-in page.
    /// </summary>
    /// <param name="email">The account's address.</param>
    /// <param name="url">The reset link.</param>
    /// <param name="linkLifetime">How long the link works.</param>
    public static EmailMessage PasswordReset(string email, string url, TimeSpan linkLifetime) =>
        new("Reset your password", "Reset your Credible password")
        {
            Paragraphs = [$"Someone, hopefully you, asked to reset the password of the Credible account for {email}."],
            Action = new EmailAction("Reset password", url),
            Notes =
            [
                LinkLifetimeNote(linkLifetime),
                "If you didn't ask for this, you can ignore this mail: your password stays the same.",
            ],
        };

    /// <summary>
    /// The mail with the link to set a password, after an administrator created the account or reset its password.
    /// </summary>
    /// <param name="email">The account's address.</param>
    /// <param name="url">The link to set the password.</param>
    /// <param name="linkLifetime">How long the link works.</param>
    /// <param name="isNewAccount">Whether the account was just created, else its password was reset.</param>
    public static EmailMessage SetPassword(string email, string url, TimeSpan linkLifetime, bool isNewAccount) =>
        new("Set your password", "Set your Credible password")
        {
            Paragraphs =
            [
                isNewAccount
                    ? $"An administrator created a Credible account for you ({email}). Set a password to sign in."
                    : $"An administrator reset the password of your Credible account ({email}). Set a new "
                        + "password to sign in again.",
            ],
            Action = new EmailAction("Set password", url),
            Notes =
            [
                LinkLifetimeNote(linkLifetime),
                "If the link has expired, ask your Credible administrator to reset your password again.",
            ],
        };

    /// <summary>
    /// Describes a link lifetime, e.g. <c>24 hours</c> or <c>3 days</c>.
    /// </summary>
    /// <param name="lifetime">The lifetime.</param>
    public static string DescribeLifetime(TimeSpan lifetime)
    {
        if (lifetime < TimeSpan.FromHours(1))
        {
            return Plural((int)Math.Round(lifetime.TotalMinutes), "minute");
        }

        if (lifetime <= TimeSpan.FromHours(48) || lifetime.Hours != 0)
        {
            return Plural((int)Math.Round(lifetime.TotalHours), "hour");
        }

        return Plural((int)lifetime.TotalDays, "day");
    }

    private static string LinkLifetimeNote(TimeSpan lifetime) => $"The link works for {DescribeLifetime(lifetime)}.";

    private static string Plural(int count, string unit) => count == 1 ? $"1 {unit}" : $"{count} {unit}s";
}
