// Licensed to the .NET Foundation under one or more agreements. The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.Globalization;
using System.Security.Claims;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Resources;
using Credible.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ExternalLoginModel : PageModel
    {
        private readonly IOptionsSnapshot<AuthenticationOptions> _authenticationOptions;
        private readonly IIdentityEmailService _emailService;
        private readonly IUserEmailStore<UserEntity> _emailStore;
        private readonly ILogger<ExternalLoginModel> _logger;
        private readonly SignInManager<UserEntity> _signInManager;
        private readonly UserManager<UserEntity> _userManager;
        private readonly IUserStore<UserEntity> _userStore;

        public ExternalLoginModel(
            SignInManager<UserEntity> signInManager,
            UserManager<UserEntity> userManager,
            IUserStore<UserEntity> userStore,
            ILogger<ExternalLoginModel> logger,
            IIdentityEmailService emailService,
            IOptionsSnapshot<AuthenticationOptions> authenticationOptions
        )
        {
            _authenticationOptions = authenticationOptions;
            _signInManager = signInManager;
            _userManager = userManager;
            _userStore = userStore;
            _emailStore = GetEmailStore();
            _logger = logger;
            _emailService = emailService;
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
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        public string ProviderDisplayName { get; set; }

        /// <summary>
        /// This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used directly from your code. This API may
        /// change or be removed in future releases.
        /// </summary>
        public string ReturnUrl { get; set; }

        public IActionResult OnGet() => RedirectToPage("./Login");

        public async Task<IActionResult> OnGetCallbackAsync(string returnUrl = null, string remoteError = null)
        {
            returnUrl = returnUrl ?? Url.Content("~/");
            if (remoteError != null)
            {
                ErrorMessage = string.Format(
                    CultureInfo.CurrentCulture,
                    SignInTexts.ExternalLoginProviderError,
                    remoteError
                );
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                ErrorMessage = SignInTexts.ExternalLoginLoadFailed;
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }

            // Sign in the user with this external login provider if the user already has a login.
            var result = await _signInManager.ExternalLoginSignInAsync(
                info.LoginProvider,
                info.ProviderKey,
                isPersistent: false,
                bypassTwoFactor: true
            );
            if (result.Succeeded)
            {
                _logger.LogInformation("User logged in with {LoginProvider} provider.", info.LoginProvider);
                return LocalRedirect(returnUrl);
            }
            if (result.IsLockedOut)
            {
                return RedirectToPage("./Lockout");
            }
            else
            {
                // If the user does not have an account, then ask the user to create an account.
                ReturnUrl = returnUrl;
                ProviderDisplayName = info.ProviderDisplayName;
                var email = info.Principal.FindFirstValue(ClaimTypes.Email);

                // An account with the email exists (e.g. created by an administrator): link the login to it.
                var existingUser = string.IsNullOrEmpty(email) ? null : await _userManager.FindByEmailAsync(email);
                if (existingUser != null)
                {
                    return await LinkAndSignInAsync(existingUser, info, returnUrl);
                }

                if (!AllowRegistration)
                {
                    _logger.LogInformation(
                        "{LoginProvider} login without an account was rejected because registration is off.",
                        info.LoginProvider
                    );
                    ErrorMessage = SignInTexts.ExternalLoginNoAccount;
                    return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
                }

                if (!string.IsNullOrEmpty(email))
                {
                    var user = new UserEntity();

                    var createResult = await CreateUserAsync(user, email, info);

                    if (createResult.Succeeded)
                    {
                        return await SendConfirmationAndRedirectAsync(user, info, email, returnUrl);
                    }
                    else
                    {
                        foreach (var error in createResult.Errors)
                        {
                            ModelState.AddModelError(string.Empty, error.Description);
                        }
                    }
                }
                else
                {
                    Input = new InputModel();
                }
                return Page();
            }
        }

        public IActionResult OnPost(string provider, string returnUrl = null)
        {
            // Request a redirect to the external login provider.
            var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return new ChallengeResult(provider, properties);
        }

        public async Task<IActionResult> OnPostConfirmationAsync(string returnUrl = null)
        {
            if (!AllowRegistration)
            {
                return NotFound();
            }

            returnUrl = returnUrl ?? Url.Content("~/");

            // Get the information about the user from the external login provider
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                ErrorMessage = SignInTexts.ExternalLoginLoadFailed;
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }

            if (ModelState.IsValid)
            {
                var user = new UserEntity();

                var result = await CreateUserAsync(user, Input.Email, info);

                if (result.Succeeded)
                {
                    return await SendConfirmationAndRedirectAsync(user, info, Input.Email, returnUrl);
                }
                else
                {
                    foreach (var error in result.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                }
            }

            ProviderDisplayName = info.ProviderDisplayName;
            ReturnUrl = returnUrl;
            return Page();
        }

        private bool AllowRegistration => _authenticationOptions.Value.AzureAd.AllowRegistration;

        private async Task<IActionResult> LinkAndSignInAsync(UserEntity user, ExternalLoginInfo info, string returnUrl)
        {
            var linkResult = await _userManager.AddLoginAsync(user, info);
            if (!linkResult.Succeeded)
            {
                ErrorMessage = string.Join(" ", linkResult.Errors.Select(e => e.Description));
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }

            _logger.LogInformation(
                "Linked the {LoginProvider} login to the existing account with ID '{UserId}'.",
                info.LoginProvider,
                user.Id
            );

            // Sign in through the new login, so that lockout and account confirmation are checked as for any login.
            var result = await _signInManager.ExternalLoginSignInAsync(
                info.LoginProvider,
                info.ProviderKey,
                isPersistent: false,
                bypassTwoFactor: true
            );
            if (result.Succeeded)
            {
                return LocalRedirect(returnUrl);
            }
            if (result.IsLockedOut)
            {
                return RedirectToPage("./Lockout");
            }

            ErrorMessage = SignInTexts.ExternalLoginNotConfirmed;
            return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
        }

        private async Task<IdentityResult> CreateUserAsync(UserEntity user, string email, ExternalLoginInfo info)
        {
            await _userStore.SetUserNameAsync(user, email, CancellationToken.None);
            await _emailStore.SetEmailAsync(user, email, CancellationToken.None);

            var result = await _userManager.CreateAsync(user);
            if (result.Succeeded)
            {
                result = await _userManager.AddLoginAsync(user, info);
            }

            return result;
        }

        private IUserEmailStore<UserEntity> GetEmailStore()
        {
            if (!_userManager.SupportsUserEmail)
            {
                throw new NotSupportedException("The default UI requires a user store with email support.");
            }
            return (IUserEmailStore<UserEntity>)_userStore;
        }

        private async Task<IActionResult> SendConfirmationAndRedirectAsync(
            UserEntity user,
            ExternalLoginInfo info,
            string email,
            string returnUrl
        )
        {
            _logger.LogInformation("User created an account using {Name} provider.", info.LoginProvider);

            await _emailService.SendEmailConfirmationAsync(user);

            // If account confirmation is required, we need to show the link if we don't have a real email sender
            if (_userManager.Options.SignIn.RequireConfirmedAccount)
            {
                return RedirectToPage("./RegisterConfirmation", new { Email = email });
            }

            await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
            return LocalRedirect(returnUrl);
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
