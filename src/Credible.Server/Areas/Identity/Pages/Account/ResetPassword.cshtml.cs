// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.Text;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace Credible.Server.Areas.Identity.Pages.Account
{
    public class ResetPasswordModel : PageModel
    {
        private readonly UserManager<UserEntity> _userManager;

        public ResetPasswordModel(UserManager<UserEntity> userManager)
        {
            _userManager = userManager;
        }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        public IActionResult OnGet(string code = null)
        {
            if (code == null)
            {
                return BadRequest(SignInTexts.ResetPasswordCodeMissing);
            }
            else
            {
                Input = new InputModel { Code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code)) };
                return Page();
            }
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var user = await _userManager.FindByEmailAsync(Input.Email);
            if (user == null)
            {
                // Don't reveal that the user does not exist
                return RedirectToPage("./ResetPasswordConfirmation");
            }

            var result = await _userManager.ResetPasswordAsync(user, Input.Code, Input.Password);
            if (result.Succeeded)
            {
                return RedirectToPage("./ResetPasswordConfirmation");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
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
            public string Code { get; set; }

            /// <summary>
            /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API
            /// may change or be removed in future releases.
            /// </summary>
            [DataType(DataType.Password)]
            [Display(Name = nameof(IdentityTexts.ConfirmPassword), ResourceType = typeof(IdentityTexts))]
            [Compare(
                "Password",
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.PasswordsDoNotMatch)
            )]
            public string ConfirmPassword { get; set; }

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

            /// <summary>
            /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API
            /// may change or be removed in future releases.
            /// </summary>
            [Required(
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.Required)
            )]
            [StringLength(
                100,
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.Length),
                MinimumLength = 8
            )]
            [DataType(DataType.Password)]
            [Display(Name = nameof(IdentityTexts.Password), ResourceType = typeof(IdentityTexts))]
            public string Password { get; set; }
        }
    }
}
