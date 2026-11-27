using System.Text;
using System.Text.Encodings.Web;
using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.WebUtilities;

namespace Credible.Server.Services;

public partial class IdentityEmailService : IIdentityEmailService
{
    private readonly IEmailSender _emailSender;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly LinkGenerator _linkGenerator;
    private readonly ILogger<IdentityEmailService> _logger;
    private readonly UserManager<UserEntity> _userManager;

    public IdentityEmailService(
        IEmailSender emailSender,
        UserManager<UserEntity> userManager,
        LinkGenerator linkGenerator,
        IHttpContextAccessor httpContextAccessor,
        ILogger<IdentityEmailService> logger
    )
    {
        _logger = logger;
        _emailSender = emailSender;
        _userManager = userManager;
        _linkGenerator = linkGenerator;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task SendEmailVerificationMessage(UserEntity user)
    {
        var userId = await _userManager.GetUserIdAsync(user);
        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        var callbackUrl = _linkGenerator.GetUriByPage(
            _httpContextAccessor.HttpContext!,
            "/Account/ConfirmEmail",
            values: new
            {
                area = "Identity",
                userId = userId,
                code = code,
                returnUrl = "/",
            },
            scheme: "https"
        );

        await _emailSender.SendEmailAsync(
            user.Email!,
            "Confirm your email",
            $"Please confirm your Credible account by <a href='{HtmlEncoder.Default.Encode(callbackUrl!)}'>clicking here</a>."
        );
    }

    public async Task<bool> TrySendSetPasswordMessageAsync(UserEntity user)
    {
        try
        {
            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            // not with the HttpContext overload: it would add the API request's route values (e.g. its version)
            var request = _httpContextAccessor.HttpContext!.Request;
            var callbackUrl = _linkGenerator.GetUriByPage(
                "/Account/ResetPassword",
                handler: null,
                values: new { area = "Identity", code },
                scheme: "https",
                host: request.Host,
                pathBase: request.PathBase
            );

            await _emailSender.SendEmailAsync(
                user.Email!,
                "Set your password",
                $"Please set the password of your Credible account by <a href='{HtmlEncoder.Default.Encode(callbackUrl!)}'>clicking here</a>."
            );

            return true;
        }
        catch (Exception ex)
        {
            LogSetPasswordMessageFailed(_logger, ex, user.Email);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The mail to set a password couldn't be sent to {Email}.")]
    private static partial void LogSetPasswordMessageFailed(ILogger logger, Exception exception, string? email);
}
