// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Credible.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Credible.Server.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ResendEmailConfirmationModel : PageModel
    {
        private readonly IIdentityEmailService _emailService;
        private readonly UserManager<UserEntity> _userManager;

        public ResendEmailConfirmationModel(UserManager<UserEntity> userManager, IIdentityEmailService emailService)
        {
            _userManager = userManager;
            _emailService = emailService;
        }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var user = await _userManager.FindByEmailAsync(Input.Email);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, IdentityTexts.VerificationEmailSent);
                return Page();
            }

            await _emailService.SendEmailConfirmationAsync(user);

            ModelState.AddModelError(string.Empty, IdentityTexts.VerificationEmailSent);
            return Page();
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
            [Display(Name = nameof(IdentityTexts.Email), ResourceType = typeof(IdentityTexts))]
            public string Email { get; set; }
        }
    }
}
