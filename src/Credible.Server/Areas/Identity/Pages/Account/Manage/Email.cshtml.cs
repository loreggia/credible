// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.Globalization;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Credible.Server.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Credible.Server.Areas.Identity.Pages.Account.Manage
{
    public class EmailModel : PageModel
    {
        private readonly IIdentityEmailService _emailService;
        private readonly UserManager<UserEntity> _userManager;

        public EmailModel(UserManager<UserEntity> userManager, IIdentityEmailService emailService)
        {
            _userManager = userManager;
            _emailService = emailService;
        }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [Display(Name = nameof(IdentityTexts.Email), ResourceType = typeof(IdentityTexts))]
        public string Email { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        public bool IsEmailConfirmed { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [TempData]
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound(
                    string.Format(CultureInfo.CurrentCulture, IdentityTexts.UserNotFound, _userManager.GetUserId(User))
                );
            }

            await LoadAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostChangeEmailAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound(
                    string.Format(CultureInfo.CurrentCulture, IdentityTexts.UserNotFound, _userManager.GetUserId(User))
                );
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var email = await _userManager.GetEmailAsync(user);
            if (Input.NewEmail != email)
            {
                await _emailService.SendEmailChangeConfirmationAsync(user, Input.NewEmail);

                StatusMessage = ManageAccountTexts.EmailChangeSent;
                return RedirectToPage();
            }

            StatusMessage = ManageAccountTexts.EmailUnchanged;
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSendVerificationEmailAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound(
                    string.Format(CultureInfo.CurrentCulture, IdentityTexts.UserNotFound, _userManager.GetUserId(User))
                );
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            await _emailService.SendEmailConfirmationAsync(user);

            StatusMessage = IdentityTexts.VerificationEmailSent;
            return RedirectToPage();
        }

        private async Task LoadAsync(UserEntity user)
        {
            var email = await _userManager.GetEmailAsync(user);
            Email = email;

            Input = new InputModel { NewEmail = email };

            IsEmailConfirmed = await _userManager.IsEmailConfirmedAsync(user);
        }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        public class InputModel
        {
            /// <summary>
            /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API
            /// may change or be removed in future releases.
            /// </summary>
            [Required(
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.Required)
            )]
            [EmailAddress(
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.EmailInvalid)
            )]
            [Display(Name = nameof(ManageAccountTexts.EmailNew), ResourceType = typeof(ManageAccountTexts))]
            public string NewEmail { get; set; }
        }
    }
}
