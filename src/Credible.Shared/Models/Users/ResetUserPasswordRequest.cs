namespace Credible.Shared.Models.Users;

/// <summary>
/// Lets a user set a new password, and confirms their email address so that they can sign in.
/// </summary>
/// <param name="Uid">The user's ID.</param>
/// <param name="GeneratePassword">
/// <c>false</c> to send the user a mail with a link to set a new password; <c>true</c> to set a generated password
/// instead and return it, e.g. when email isn't configured.
/// </param>
public record ResetUserPasswordRequest(Guid Uid, bool GeneratePassword = false);
