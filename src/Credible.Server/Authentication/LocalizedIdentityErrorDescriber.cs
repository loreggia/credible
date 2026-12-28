using System.Globalization;
using Credible.Server.Resources;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Authentication;

/// <summary>
/// ASP.NET Core Identity's errors in the request's language.
/// </summary>
public class LocalizedIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError ConcurrencyFailure() =>
        Create(nameof(ConcurrencyFailure), IdentityErrorTexts.ConcurrencyFailure);

    public override IdentityError DefaultError() => Create(nameof(DefaultError), IdentityErrorTexts.DefaultError);

    public override IdentityError DuplicateEmail(string email) =>
        Create(nameof(DuplicateEmail), IdentityErrorTexts.DuplicateEmail, email);

    public override IdentityError DuplicateRoleName(string role) =>
        Create(nameof(DuplicateRoleName), IdentityErrorTexts.DuplicateRoleName, role);

    public override IdentityError DuplicateUserName(string userName) =>
        Create(nameof(DuplicateUserName), IdentityErrorTexts.DuplicateUserName, userName);

    public override IdentityError InvalidEmail(string? email) =>
        Create(nameof(InvalidEmail), IdentityErrorTexts.InvalidEmail, email);

    public override IdentityError InvalidRoleName(string? role) =>
        Create(nameof(InvalidRoleName), IdentityErrorTexts.InvalidRoleName, role);

    public override IdentityError InvalidToken() => Create(nameof(InvalidToken), IdentityErrorTexts.InvalidToken);

    public override IdentityError InvalidUserName(string? userName) =>
        Create(nameof(InvalidUserName), IdentityErrorTexts.InvalidUserName, userName);

    public override IdentityError LoginAlreadyAssociated() =>
        Create(nameof(LoginAlreadyAssociated), IdentityErrorTexts.LoginAlreadyAssociated);

    public override IdentityError PasswordMismatch() =>
        Create(nameof(PasswordMismatch), IdentityErrorTexts.PasswordMismatch);

    public override IdentityError PasswordRequiresDigit() =>
        Create(nameof(PasswordRequiresDigit), IdentityErrorTexts.PasswordRequiresDigit);

    public override IdentityError PasswordRequiresLower() =>
        Create(nameof(PasswordRequiresLower), IdentityErrorTexts.PasswordRequiresLower);

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Create(nameof(PasswordRequiresNonAlphanumeric), IdentityErrorTexts.PasswordRequiresNonAlphanumeric);

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Create(nameof(PasswordRequiresUniqueChars), IdentityErrorTexts.PasswordRequiresUniqueChars, uniqueChars);

    public override IdentityError PasswordRequiresUpper() =>
        Create(nameof(PasswordRequiresUpper), IdentityErrorTexts.PasswordRequiresUpper);

    public override IdentityError PasswordTooShort(int length) =>
        Create(nameof(PasswordTooShort), IdentityErrorTexts.PasswordTooShort, length);

    public override IdentityError RecoveryCodeRedemptionFailed() =>
        Create(nameof(RecoveryCodeRedemptionFailed), IdentityErrorTexts.RecoveryCodeRedemptionFailed);

    public override IdentityError UserAlreadyHasPassword() =>
        Create(nameof(UserAlreadyHasPassword), IdentityErrorTexts.UserAlreadyHasPassword);

    public override IdentityError UserAlreadyInRole(string role) =>
        Create(nameof(UserAlreadyInRole), IdentityErrorTexts.UserAlreadyInRole, role);

    public override IdentityError UserLockoutNotEnabled() =>
        Create(nameof(UserLockoutNotEnabled), IdentityErrorTexts.UserLockoutNotEnabled);

    public override IdentityError UserNotInRole(string role) =>
        Create(nameof(UserNotInRole), IdentityErrorTexts.UserNotInRole, role);

    private static IdentityError Create(string code, string text, params object?[] arguments) =>
        new() { Code = code, Description = string.Format(CultureInfo.CurrentCulture, text, arguments) };
}
