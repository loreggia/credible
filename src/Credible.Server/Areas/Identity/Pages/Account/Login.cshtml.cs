// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Credible.Server.Areas.Identity.Pages.Account;

public class LoginModel : PageModel
{
    private readonly IAdminTokenProvider _adminTokenProvider;
    private readonly AdminUserService _adminUserService;
    private readonly ILogger<LoginModel> _logger;
    private readonly SignInManager<UserEntity> _signInManager;

    public LoginModel(
        SignInManager<UserEntity> signInManager,
        IAdminTokenProvider adminTokenProvider,
        AdminUserService adminUserService,
        ILogger<LoginModel> logger
    )
    {
        _adminUserService = adminUserService;
        _signInManager = signInManager;
        _adminTokenProvider = adminTokenProvider;
        _logger = logger;
    }

    /// <summary>
    /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
    /// change or be removed in future releases.
    /// </summary>
    [TempData]
    public string ErrorMessage { get; set; }

    /// <summary>
    /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
    /// change or be removed in future releases.
    /// </summary>
    public IList<AuthenticationScheme> ExternalLogins { get; set; }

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
    public string ReturnUrl { get; set; }

    public async Task OnGetAsync(string returnUrl = null)
    {
        if (!string.IsNullOrEmpty(ErrorMessage))
        {
            ModelState.AddModelError(string.Empty, ErrorMessage);
        }

        returnUrl ??= Url.Content("~/");

        // Clear the existing external cookie to ensure a clean login process
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");

        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

        if (ModelState.IsValid)
        {
            if (Input.Password == _adminTokenProvider.Token)
            {
                var (user, adminResult) = await _adminUserService.GetOrCreateAdminAsync(Input.Email);
                if (user == null)
                {
                    foreach (var error in adminResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }

                    return Page();
                }

                await _signInManager.SignInAsync(user, false);
                _logger.LogInformation("User with ID '{UserId}' logged in with the admin token.", user.Id);
                return LocalRedirect(returnUrl);
            }
            // This doesn't count login failures towards account lockout To enable password failures to trigger account lockout, set lockoutOnFailure: true
            var result = await _signInManager.PasswordSignInAsync(
                Input.Email,
                Input.Password,
                Input.RememberMe,
                lockoutOnFailure: false
            );
            if (result.Succeeded)
            {
                _logger.LogInformation("User logged in.");
                return LocalRedirect(returnUrl);
            }
            if (result.RequiresTwoFactor)
            {
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
            }
            if (result.IsLockedOut)
            {
                _logger.LogWarning("User account locked out.");
                return RedirectToPage("./Lockout");
            }
            else
            {
                ModelState.AddModelError(string.Empty, SignInTexts.LogInInvalid);
                return Page();
            }
        }

        // If we got this far, something failed, redisplay form
        return Page();
    }

    /// <summary>
    /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
    /// change or be removed in future releases.
    /// </summary>
    public class InputModel
    {
        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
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
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [Required(
            ErrorMessageResourceType = typeof(IdentityValidationTexts),
            ErrorMessageResourceName = nameof(IdentityValidationTexts.Required)
        )]
        [DataType(DataType.Password)]
        [Display(Name = nameof(IdentityTexts.Password), ResourceType = typeof(IdentityTexts))]
        public string Password { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [Display(Name = nameof(SignInTexts.RememberMe), ResourceType = typeof(SignInTexts))]
        public bool RememberMe { get; set; }
    }
}
