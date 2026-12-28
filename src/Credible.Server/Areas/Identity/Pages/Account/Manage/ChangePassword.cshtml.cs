// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.Globalization;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Credible.Server.Areas.Identity.Pages.Account.Manage
{
    public class ChangePasswordModel : PageModel
    {
        private readonly ILogger<ChangePasswordModel> _logger;
        private readonly SignInManager<UserEntity> _signInManager;
        private readonly UserManager<UserEntity> _userManager;

        public ChangePasswordModel(
            UserManager<UserEntity> userManager,
            SignInManager<UserEntity> signInManager,
            ILogger<ChangePasswordModel> logger
        )
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _logger = logger;
        }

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

            var hasPassword = await _userManager.HasPasswordAsync(user);
            if (!hasPassword)
            {
                return RedirectToPage("./SetPassword");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound(
                    string.Format(CultureInfo.CurrentCulture, IdentityTexts.UserNotFound, _userManager.GetUserId(User))
                );
            }

            var changePasswordResult = await _userManager.ChangePasswordAsync(
                user,
                Input.OldPassword,
                Input.NewPassword
            );
            if (!changePasswordResult.Succeeded)
            {
                foreach (var error in changePasswordResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return Page();
            }

            await _signInManager.RefreshSignInAsync(user);
            _logger.LogInformation("User changed their password successfully.");
            StatusMessage = ManageAccountTexts.PasswordChanged;

            return RedirectToPage();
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
            [DataType(DataType.Password)]
            [Display(Name = nameof(IdentityTexts.ConfirmPassword), ResourceType = typeof(IdentityTexts))]
            [Compare(
                "NewPassword",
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
            [StringLength(
                100,
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.Length),
                MinimumLength = 8
            )]
            [DataType(DataType.Password)]
            [Display(Name = nameof(IdentityTexts.NewPassword), ResourceType = typeof(IdentityTexts))]
            public string NewPassword { get; set; }

            /// <summary>
            /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API
            /// may change or be removed in future releases.
            /// </summary>
            [Required(
                ErrorMessageResourceType = typeof(IdentityValidationTexts),
                ErrorMessageResourceName = nameof(IdentityValidationTexts.Required)
            )]
            [DataType(DataType.Password)]
            [Display(Name = nameof(ManageAccountTexts.CurrentPassword), ResourceType = typeof(ManageAccountTexts))]
            public string OldPassword { get; set; }
        }
    }
}
