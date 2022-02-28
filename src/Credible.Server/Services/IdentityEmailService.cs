using System.Text;
using System.Text.Encodings.Web;
using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.WebUtilities;

namespace Credible.Server.Services
{
    public class IdentityEmailService : IIdentityEmailService
    {
        private readonly IEmailSender _emailSender;
        private readonly IUrlHelper _urlHelper;
        private readonly UserManager<UserEntity> _userManager;

        public IdentityEmailService(IEmailSender emailSender, UserManager<UserEntity> userManager, IUrlHelper urlHelper)
        {
            _emailSender = emailSender;
            _userManager = userManager;
            _urlHelper = urlHelper;
        }

        public async Task SendEmailVerificationMessage(UserEntity user)
        {
            var userId = await _userManager.GetUserIdAsync(user);
            var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = _urlHelper.Page(
                "/Account/ConfirmEmail",
                pageHandler: null,
                values: new { area = "Identity", userId = userId, code = code, returnUrl = "/" },
                protocol: "https");

            await _emailSender.SendEmailAsync(user.Email, "Confirm your email",
                $"Please confirm your Credible account by <a href='{HtmlEncoder.Default.Encode(callbackUrl!)}'>clicking here</a>.");
        }
    }
}
