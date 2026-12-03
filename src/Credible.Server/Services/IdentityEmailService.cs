using System.Text;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Credible.Server.Services;

public partial class IdentityEmailService : IIdentityEmailService
{
    private readonly IEmailSender _emailSender;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly LinkGenerator _linkGenerator;
    private readonly ILogger<IdentityEmailService> _logger;
    private readonly IOptions<DataProtectionTokenProviderOptions> _tokenOptions;
    private readonly UserManager<UserEntity> _userManager;

    public IdentityEmailService(
        IEmailSender emailSender,
        UserManager<UserEntity> userManager,
        LinkGenerator linkGenerator,
        IHttpContextAccessor httpContextAccessor,
        IOptions<DataProtectionTokenProviderOptions> tokenOptions,
        ILogger<IdentityEmailService> logger
    )
    {
        _logger = logger;
        _emailSender = emailSender;
        _userManager = userManager;
        _linkGenerator = linkGenerator;
        _httpContextAccessor = httpContextAccessor;
        _tokenOptions = tokenOptions;
    }

    public async Task SendEmailConfirmationAsync(UserEntity user)
    {
        var email = await _userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("No email.");
        var userId = await _userManager.GetUserIdAsync(user);
        var code = Encode(await _userManager.GenerateEmailConfirmationTokenAsync(user));
        var url = GetPageUrl(
            "/Account/ConfirmEmail",
            new
            {
                area = "Identity",
                userId,
                code,
                returnUrl = "/",
            }
        );

        await _emailSender.SendAsync(
            email,
            new EmailMessage("Confirm your email address", "Confirm your email address")
            {
                Paragraphs = [$"Confirm that {email} is your address to finish setting up your Credible account."],
                Action = new EmailAction("Confirm email address", url),
                Notes = [LinkLifetimeNote, "If you didn't expect this mail, you can ignore it."],
            }
        );
    }

    public async Task SendEmailChangeConfirmationAsync(UserEntity user, string newEmail)
    {
        var email = await _userManager.GetEmailAsync(user);
        var userId = await _userManager.GetUserIdAsync(user);
        var code = Encode(await _userManager.GenerateChangeEmailTokenAsync(user, newEmail));
        var url = GetPageUrl(
            "/Account/ConfirmEmailChange",
            new
            {
                area = "Identity",
                userId,
                email = newEmail,
                code,
            }
        );

        await _emailSender.SendAsync(
            newEmail,
            new EmailMessage("Confirm your new email address", "Confirm your new email address")
            {
                Paragraphs =
                [
                    "You asked to change the email address of your Credible account. Confirm the new address to "
                        + "finish the change: until then, your current address stays in use.",
                ],
                Details =
                    email == null
                        ? [new EmailDetail("New address", newEmail)]
                        : [new EmailDetail("Current address", email), new EmailDetail("New address", newEmail)],
                Action = new EmailAction("Confirm new address", url),
                Notes =
                [
                    LinkLifetimeNote,
                    "If you didn't ask for this, you can ignore this mail: your address stays the same.",
                ],
            }
        );
    }

    public async Task SendPasswordResetAsync(UserEntity user)
    {
        var email = await _userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("No email.");
        var url = await GetResetPasswordUrlAsync(user);

        await _emailSender.SendAsync(
            email,
            new EmailMessage("Reset your password", "Reset your Credible password")
            {
                Paragraphs =
                [
                    $"Someone, hopefully you, asked to reset the password of the Credible account for {email}.",
                ],
                Action = new EmailAction("Reset password", url),
                Notes =
                [
                    LinkLifetimeNote,
                    "If you didn't ask for this, you can ignore this mail: your password stays the same.",
                ],
            }
        );
    }

    public async Task<bool> TrySendSetPasswordMessageAsync(UserEntity user, bool isNewAccount)
    {
        try
        {
            var email = await _userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("No email.");
            var url = await GetResetPasswordUrlAsync(user);

            await _emailSender.SendAsync(
                email,
                new EmailMessage("Set your password", "Set your Credible password")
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
                        LinkLifetimeNote,
                        "If the link has expired, ask your Credible administrator to reset your password again.",
                    ],
                }
            );

            return true;
        }
        catch (Exception ex)
        {
            LogSetPasswordMessageFailed(_logger, ex, user.Email);
            return false;
        }
    }

    /// <summary>
    /// How long the links work: the lifetime of the tokens of the default token provider, which creates the email
    /// confirmation, change email and password reset tokens.
    /// </summary>
    private string LinkLifetimeNote => $"The link works for {DescribeLifetime(_tokenOptions.Value.TokenLifespan)}.";

    /// <summary>
    /// Describes a token lifetime, e.g. <c>24 hours</c> or <c>3 days</c>.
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

    private static string Plural(int count, string unit) => count == 1 ? $"1 {unit}" : $"{count} {unit}s";

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private async Task<string> GetResetPasswordUrlAsync(UserEntity user)
    {
        var code = Encode(await _userManager.GeneratePasswordResetTokenAsync(user));
        return GetPageUrl("/Account/ResetPassword", new { area = "Identity", code });
    }

    /// <summary>
    /// The absolute URL of an Identity page on the host of the current request.
    /// </summary>
    /// <param name="page">The page, e.g. <c>/Account/ConfirmEmail</c>.</param>
    /// <param name="values">The route values, with the area.</param>
    private string GetPageUrl(string page, object values)
    {
        // not with the HttpContext overload: it would add the current request's route values (e.g. the API version)
        var request = _httpContextAccessor.HttpContext!.Request;
        return _linkGenerator.GetUriByPage(
            page,
            handler: null,
            values: values,
            scheme: "https",
            host: request.Host,
            pathBase: request.PathBase
        ) ?? throw new InvalidOperationException($"There is no link to the page {page}.");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The mail to set a password couldn't be sent to {Email}.")]
    private static partial void LogSetPasswordMessageFailed(ILogger logger, Exception exception, string? email);
}
