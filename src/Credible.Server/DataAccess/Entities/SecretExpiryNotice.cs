namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// The expiry mails sent for a secret value, see <see cref="Jobs.SecretExpiryNotificationJob"/>.
/// </summary>
public enum SecretExpiryNotice
{
    /// <summary>
    /// No mail was sent.
    /// </summary>
    None = 0,

    /// <summary>
    /// The mail that the value expires soon was sent.
    /// </summary>
    Warning = 1,

    /// <summary>
    /// The mail that the value has expired was sent.
    /// </summary>
    Expired = 2,
}
