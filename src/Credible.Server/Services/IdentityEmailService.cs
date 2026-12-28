using System.Globalization;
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

    public async Task SendEmailConfirmationAsync(UserEntity user, bool isOwnRequest = true)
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

        await _emailSender.SendAsync(email, GetLanguage(user, isOwnRequest), () =>
            IdentityEmails.EmailConfirmation(email, url, LinkLifetime)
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

        await _emailSender.SendAsync(newEmail, GetLanguage(user, isOwnRequest: true), () =>
            IdentityEmails.EmailChangeConfirmation(email, newEmail, url, LinkLifetime)
        );
    }

    public async Task SendPasswordResetAsync(UserEntity user)
    {
        var email = await _userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("No email.");
        var url = await GetResetPasswordUrlAsync(user);

        await _emailSender.SendAsync(email, GetLanguage(user, isOwnRequest: true), () =>
            IdentityEmails.PasswordReset(email, url, LinkLifetime)
        );
    }

    public async Task<bool> TrySendSetPasswordMessageAsync(UserEntity user, bool isNewAccount)
    {
        try
        {
            var email = await _userManager.GetEmailAsync(user) ?? throw new InvalidOperationException("No email.");
            var url = await GetResetPasswordUrlAsync(user);

            await _emailSender.SendAsync(email, GetLanguage(user, isOwnRequest: false), () =>
                IdentityEmails.SetPassword(email, url, LinkLifetime, isNewAccount)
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
    private TimeSpan LinkLifetime => _tokenOptions.Value.TokenLifespan;

    /// <summary>
    /// The language of a mail to the user, or null for the default one.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="isOwnRequest">Whether the user caused the mail, so the request is in their language.</param>
    private static string? GetLanguage(UserEntity user, bool isOwnRequest) =>
        user.Language ?? (isOwnRequest ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : null);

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
