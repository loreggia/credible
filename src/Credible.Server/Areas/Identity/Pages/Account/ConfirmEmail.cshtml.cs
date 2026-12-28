// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.Globalization;
using System.Text;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace Credible.Server.Areas.Identity.Pages.Account
{
    public class ConfirmEmailModel : PageModel
    {
        private readonly UserManager<UserEntity> _userManager;

        public ConfirmEmailModel(UserManager<UserEntity> userManager)
        {
            _userManager = userManager;
        }

        /// <summary>
        /// Whether <see cref="StatusMessage"/> is an error.
        /// </summary>
        public bool IsError { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGetAsync(string userId, string code)
        {
            if (userId == null || code == null)
            {
                return RedirectToPage("/Index");
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound(string.Format(CultureInfo.CurrentCulture, IdentityTexts.UserNotFound, userId));
            }

            code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            var result = await _userManager.ConfirmEmailAsync(user, code);
            StatusMessage = result.Succeeded ? SignInTexts.ConfirmEmailSucceeded : SignInTexts.ConfirmEmailFailed;
            IsError = !result.Succeeded;
            return Page();
        }
    }
}
