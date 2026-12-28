// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Areas.Identity.Pages.Account;

public class RegisterModel : PageModel
{
    private readonly IOptionsSnapshot<AuthenticationOptions> _authenticationOptions;
    private readonly IIdentityEmailService _emailService;
    private readonly IUserEmailStore<UserEntity> _emailStore;
    private readonly ILogger<RegisterModel> _logger;
    private readonly SignInManager<UserEntity> _signInManager;
    private readonly UserManager<UserEntity> _userManager;
    private readonly IUserStore<UserEntity> _userStore;

    public RegisterModel(
        UserManager<UserEntity> userManager,
        IUserStore<UserEntity> userStore,
        SignInManager<UserEntity> signInManager,
        ILogger<RegisterModel> logger,
        IIdentityEmailService emailService,
        IOptionsSnapshot<AuthenticationOptions> authenticationOptions
    )
    {
        _authenticationOptions = authenticationOptions;
        _userManager = userManager;
        _userStore = userStore;
        _emailStore = GetEmailStore();
        _signInManager = signInManager;
        _logger = logger;
        _emailService = emailService;
    }

    /// <summary>
    ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
    ///     directly from your code. This API may change or be removed in future releases.
    /// </summary>
    public IList<AuthenticationScheme> ExternalLogins { get; set; }

    /// <summary>
    ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
    ///     directly from your code. This API may change or be removed in future releases.
    /// </summary>
    [BindProperty]
    public InputModel Input { get; set; }

    /// <summary>
    ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
    ///     directly from your code. This API may change or be removed in future releases.
    /// </summary>
    public string ReturnUrl { get; set; }

    public async Task<IActionResult> OnGetAsync(string returnUrl = null)
    {
        if (!_authenticationOptions.Value.AllowRegistration)
        {
            return NotFound();
        }

        ReturnUrl = returnUrl;
        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string returnUrl = null)
    {
        if (!_authenticationOptions.Value.AllowRegistration)
        {
            return NotFound();
        }

        returnUrl ??= Url.Content("~/");
        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
        if (ModelState.IsValid)
        {
            var user = CreateUser();

            await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
            await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
            var result = await _userManager.CreateAsync(user, Input.Password);

            if (result.Succeeded)
            {
                _logger.LogInformation("User created a new account with password.");

                var userCount = await _userManager.Users.CountAsync();
                if (userCount == 1)
                {
                    var roleResult = await _userManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
                    if (roleResult.Succeeded)
                    {
                        _logger.LogInformation("Added user to admin role.");
                    }
                    else
                    {
                        _logger.LogWarning("Could not add user to admin role. Result: {result}", roleResult.ToString());
                    }
                }

                await _emailService.SendEmailConfirmationAsync(user);

                if (_userManager.Options.SignIn.RequireConfirmedAccount)
                {
                    return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl = returnUrl });
                }
                else
                {
                    await _signInManager.SignInAsync(user, isPersistent: false);
                    return LocalRedirect(returnUrl);
                }
            }
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        // If we got this far, something failed, redisplay form
        return Page();
    }

    private UserEntity CreateUser()
    {
        try
        {
            return Activator.CreateInstance<UserEntity>();
        }
        catch
        {
            throw new InvalidOperationException(
                $"Can't create an instance of '{nameof(UserEntity)}'. "
                    + $"Ensure that '{nameof(UserEntity)}' is not an abstract class and has a parameterless constructor, or alternatively "
                    + "override the register page in /Areas/Identity/Pages/Account/Register.cshtml"
            );
        }
    }

    private IUserEmailStore<UserEntity> GetEmailStore()
    {
        if (!_userManager.SupportsUserEmail)
        {
            throw new NotSupportedException("The default UI requires a user store with email support.");
        }
        return (IUserEmailStore<UserEntity>)_userStore;
    }

    /// <summary>
    ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
    ///     directly from your code. This API may change or be removed in future releases.
    /// </summary>
    public class InputModel
    {
        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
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
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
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
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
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
