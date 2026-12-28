using System.Globalization;
using Credible.Server.Infrastructure.Email;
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
        var description = expiry.Describe(now);
        var expired = expiry.ExpiresAt <= now;
        var consequence = (expired, blockExpired) switch
        {
            (true, true) => "Credible no longer hands it out: pipelines that use it fail until it has a new value.",
            (true, false) => "Pipelines that use it still get it, with a warning.",
            (false, true) => "Once it has expired, Credible no longer hands it out and pipelines that use it fail.",
            (false, false) => "Once it has expired, pipelines that use it get a warning.",
        };

        return new EmailMessage($"Credible: {name} {description}", $"A secret {description}")
        {
            Paragraphs =
            [
                $"The value of {name} {description}. {consequence}",
                "Set a new value, or change its expiry, to stop these mails.",
            ],
            Details =
            [
                new EmailDetail("Secret", path),
                new EmailDetail("Environment", environment ?? "All (default value)"),
                new EmailDetail(
                    expired ? "Expired" : "Expires",
                    string.Create(CultureInfo.InvariantCulture, $"{expiry.ExpiresAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC")
                ),
            ],
            Action = url == null ? null : new EmailAction("Open in Credible", url),
            Notes =
            [
                toConfiguredRecipients
                    ? "You get these mails because you are one of the configured expiry notification recipients."
                    : "You get these mails because you can write to the secret's folder.",
            ],
        };
    }
}
