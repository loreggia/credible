// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Credible.Server.Areas.Identity.Pages.Account;

public class LoginModel : PageModel
{
    private readonly IAdminTokenProvider _adminTokenProvider;
    private readonly ILogger<LoginModel> _logger;
    private readonly SignInManager<UserEntity> _signInManager;

    public LoginModel(
        SignInManager<UserEntity> signInManager,
        IAdminTokenProvider adminTokenProvider,
        ILogger<LoginModel> logger
    )
    {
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
                var user = await _signInManager.UserManager.FindByNameAsync(Input.Email);
                if (user == null)
                {
                    user = new UserEntity
                    {
                        Email = Input.Email,
                        UserName = Input.Email,
                        EmailConfirmed = true,
                        LockoutEnabled = false,
                    };
                    var userPassword = RandomStringGenerator.GetString(16);
                    await _signInManager.UserManager.CreateAsync(user, userPassword);
                    _logger.LogInformation("New admin user created with password: {userPassword}", userPassword);
                }

                await _signInManager.UserManager.SetLockoutEnabledAsync(user, false);

                if (!await _signInManager.UserManager.IsInRoleAsync(user, SharedGlobals.Roles.Admin))
                {
                    await _signInManager.UserManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
                }

                await _signInManager.SignInAsync(user, false);
                _logger.LogInformation("User logged in with admin token: {userName}.", Input.Email);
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
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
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
        [Required]
        [EmailAddress]
        public string Email { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        [Display(Name = "Remember me?")]
        public bool RememberMe { get; set; }
    }
}
