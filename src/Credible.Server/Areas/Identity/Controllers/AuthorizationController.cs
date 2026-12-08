using System.Security.Claims;
using Credible.Server.Areas.Identity.ViewModels;
using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Extensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Primitives;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Areas.Identity.Controllers;

// the area of its views (Areas/Identity/Views), as the routes are absolute
[Area("Identity")]
public class AuthorizationController : Controller
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly ClientApplicationPrincipalFactory _applicationPrincipalFactory;
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly IOpenIddictScopeManager _scopeManager;
    private readonly SignInManager<UserEntity> _signInManager;
    private readonly UserManager<UserEntity> _userManager;

    public AuthorizationController(
        IOpenIddictApplicationManager applicationManager,
        IOpenIddictAuthorizationManager authorizationManager,
        IOpenIddictScopeManager scopeManager,
        SignInManager<UserEntity> signInManager,
        UserManager<UserEntity> userManager,
        ClientApplicationPrincipalFactory applicationPrincipalFactory
    )
    {
        _applicationManager = applicationManager;
        _authorizationManager = authorizationManager;
        _scopeManager = scopeManager;
        _signInManager = signInManager;
        _userManager = userManager;
        _applicationPrincipalFactory = applicationPrincipalFactory;
    }

    [Authorize, FormValueRequired("submit.Accept")]
    [HttpPost("~/connect/authorize"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        // Retrieve the profile of the logged in user.
        var user = await _userManager.GetUserAsync(User)
            ?? throw new InvalidOperationException("The user details cannot be retrieved.");

        // Retrieve the application details from the database.
        var application = await _applicationManager.FindByClientIdAsync(request.ClientId!)
            ?? throw new InvalidOperationException(
                "Details concerning the calling client application cannot be found."
            );

        // Retrieve the permanent authorizations associated with the user and the calling client application.
        var authorizations = await _authorizationManager
            .FindAsync(
                subject: await _userManager.GetUserIdAsync(user),
                client: (await _applicationManager.GetIdAsync(application))!,
                status: Statuses.Valid,
                type: AuthorizationTypes.Permanent,
                scopes: request.GetScopes()
            )
            .ToListAsync();

        // Note: the same check is already made in the other action but is repeated
        // here to ensure a malicious user can't abuse this POST-only endpoint and
        // force it to return a valid response without the external authorization.
        if (
            authorizations.Count == 0
            && await _applicationManager.HasConsentTypeAsync(application, ConsentTypes.External)
        )
        {
            return Forbid(
                authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                properties: new AuthenticationProperties(
                    new Dictionary<string, string?>
                    {
                        [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.ConsentRequired,
                        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                            "The logged in user is not allowed to access this client application.",
                    }
                )
            );
        }

        var principal = await CreateSignInPrincipalAsync(user, application, request, authorizations.Count > 0);

        // Returning a SignInResult will ask OpenIddict to issue the appropriate access/identity tokens.
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        // If prompt=login was specified by the client application,
        // immediately return the user agent to the login page.
        if (request.HasPromptValue(PromptValues.Login))
        {
            // To avoid endless login -> authorization redirects, the prompt=login flag
            // is removed from the authorization request payload before redirecting the user.
            var prompt = string.Join(" ", request.GetPromptValues().Remove(PromptValues.Login));

            var parameters = Request.HasFormContentType
                ? Request.Form.Where(parameter => parameter.Key != Parameters.Prompt).ToList()
                : Request.Query.Where(parameter => parameter.Key != Parameters.Prompt).ToList();

            parameters.Add(KeyValuePair.Create(Parameters.Prompt, new StringValues(prompt)));

            return Challenge(
                authenticationSchemes: IdentityConstants.ApplicationScheme,
                properties: new AuthenticationProperties
                {
                    RedirectUri = Request.PathBase + Request.Path + QueryString.Create(parameters),
                }
            );
        }

        // Retrieve the user principal stored in the authentication cookie.
        // If a max_age parameter was provided, ensure that the cookie is not too old.
        // If the user principal can't be extracted or the cookie is too old, redirect the user to the login page.
        var result = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (
            !result.Succeeded
            || (
                request.MaxAge != null
                && result.Properties?.IssuedUtc != null
                && DateTimeOffset.UtcNow - result.Properties.IssuedUtc > TimeSpan.FromSeconds(request.MaxAge.Value)
            )
        )
        {
            // If the client application requested promptless authentication,
            // return an error indicating that the user is not logged in.
            if (request.HasPromptValue(PromptValues.None))
            {
                return Forbid(
                    authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                    properties: new AuthenticationProperties(
                        new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.LoginRequired,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                                "The user is not logged in.",
                        }
                    )
                );
            }

            return Challenge(
                authenticationSchemes: IdentityConstants.ApplicationScheme,
                properties: new AuthenticationProperties
                {
                    RedirectUri =
                        Request.PathBase
                        + Request.Path
                        + QueryString.Create(
                            Request.HasFormContentType ? Request.Form.ToList() : Request.Query.ToList()
                        ),
                }
            );
        }

        // Retrieve the profile of the logged in user.
        var user = await _userManager.GetUserAsync(result.Principal)
            ?? throw new InvalidOperationException("The user details cannot be retrieved.");

        // Retrieve the application details from the database.
        var application = await _applicationManager.FindByClientIdAsync(request.ClientId!)
            ?? throw new InvalidOperationException(
                "Details concerning the calling client application cannot be found."
            );

        // Retrieve the permanent authorizations associated with the user and the calling client application.
        var authorizations = await _authorizationManager
            .FindAsync(
                subject: await _userManager.GetUserIdAsync(user),
                client: (await _applicationManager.GetIdAsync(application))!,
                status: Statuses.Valid,
                type: AuthorizationTypes.Permanent,
                scopes: request.GetScopes()
            )
            .ToListAsync();

        switch (await _applicationManager.GetConsentTypeAsync(application))
        {
            // If the consent is external (e.g when authorizations are granted by a sysadmin),
            // immediately return an error if no authorization can be found in the database.
            case ConsentTypes.External when authorizations.Count == 0:
                return Forbid(
                    authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                    properties: new AuthenticationProperties(
                        new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.ConsentRequired,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                                "The logged in user is not allowed to access this client application.",
                        }
                    )
                );

            // If the consent is implicit or if an authorization was found,
            // return an authorization response without displaying the consent form.
            case ConsentTypes.Implicit:
            case ConsentTypes.External when authorizations.Count > 0:
            case ConsentTypes.Explicit when authorizations.Count > 0 && !request.HasPromptValue(PromptValues.Consent):
                var principal = await CreateSignInPrincipalAsync(user, application, request, authorizations.Count > 0);
                return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

            // At this point, no authorization was found in the database and an error must be returned
            // if the client application specified prompt=none in the authorization request.
            case ConsentTypes.Explicit when request.HasPromptValue(PromptValues.None):
            case ConsentTypes.Systematic when request.HasPromptValue(PromptValues.None):
                return Forbid(
                    authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                    properties: new AuthenticationProperties(
                        new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.ConsentRequired,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                                "Interactive user consent is required.",
                        }
                    )
                );

            // In every other case, render the consent form.
            default:
                return View(
                    new AuthorizeViewModel
                    {
                        ApplicationName = await _applicationManager.GetDisplayNameAsync(application) ?? string.Empty,
                        Scope = request.Scope ?? string.Empty,
                    }
                );
        }
    }

    [Authorize, FormValueRequired("submit.Deny")]
    [HttpPost("~/connect/authorize"), ValidateAntiForgeryToken]
    public IActionResult Deny() => Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

    [HttpPost("~/connect/token"), Produces("application/json")]
    public async Task<IActionResult> Exchange()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        if (
            request.IsAuthorizationCodeGrantType()
            || request.IsDeviceCodeGrantType()
            || request.IsRefreshTokenGrantType()
        )
        {
            // Retrieve the claims principal stored in the authorization code/device code/refresh token.
            var principal = (
                await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)
            ).Principal;

            if (principal == null)
            {
                throw new InvalidOperationException("Invalid token");
            }

            // the user of the code or token, as long as their security stamp hasn't changed since (e.g. a new password)
            var user = await _signInManager.ValidateSecurityStampAsync(principal);
            if (user == null)
            {
                return Forbid(
                    authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                    properties: new AuthenticationProperties(
                        new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidGrant,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                                "The token is no longer valid.",
                        }
                    )
                );
            }

            // Ensure the user is still allowed to sign in.
            if (!await _signInManager.CanSignInAsync(user))
            {
                return Forbid(
                    authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                    properties: new AuthenticationProperties(
                        new Dictionary<string, string?>
                        {
                            [OpenIddictServerAspNetCoreConstants.Properties.Error] = Errors.InvalidGrant,
                            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] =
                                "The user is no longer allowed to sign in.",
                        }
                    )
                );
            }

            principal = WithCurrentUserClaims(principal, await _signInManager.CreateUserPrincipalAsync(user));

            foreach (var claim in principal.Claims)
            {
                claim.SetDestinations(GetDestinations(claim, principal));
            }

            // Returning a SignInResult will ask OpenIddict to issue the appropriate access/identity tokens.
            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        if (request.IsClientCredentialsGrantType())
        {
            // Note: the client credentials are automatically validated by OpenIddict:
            // if the client_id or the client assertion is invalid, this action won't be invoked.
            var clientId = request.ClientId!;

            var principal = await _applicationPrincipalFactory.CreatePrincipalAsync(clientId, request.GetScopes());

            foreach (var claim in principal.Claims)
            {
                claim.SetDestinations(GetDestinations(claim, principal));
            }

            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        throw new InvalidOperationException("The specified grant type is not supported.");
    }

    /// <summary>
    /// The device flow's verification page (e.g. of <c>credible login --device</c>): asks for the user code, unless the
    /// link already has it, and which application it belongs to.
    /// </summary>
    [Authorize, HttpGet("~/connect/verify"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Verify()
    {
        var request = HttpContext.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("The OpenID Connect request cannot be retrieved.");

        // without a code (the verification_uri rather than verification_uri_complete), the form asks for it
        if (string.IsNullOrEmpty(request.UserCode))
        {
            return View(new VerifyViewModel());
        }

        // the principal OpenIddict stored with the user code, if the code is valid
        var result = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (
            result.Succeeded
            && result.Principal.GetClaim(Claims.ClientId) is { Length: > 0 } clientId
            && await _applicationManager.FindByClientIdAsync(clientId) is { } application
        )
        {
            return View(
                new VerifyViewModel
                {
                    ApplicationName = await _applicationManager.GetDisplayNameAsync(application) ?? clientId,
                    Scope = string.Join(" ", result.Principal.GetScopes()),
                    UserCode = request.UserCode,
                }
            );
        }

        return View(
            new VerifyViewModel
            {
                Error = "The code is invalid or has expired. Check that you typed it correctly, or start again.",
            }
        );
    }

    [Authorize, FormValueRequired("submit.Accept")]
    [HttpPost("~/connect/verify"), ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyAccept()
    {
        var user = await _userManager.GetUserAsync(User)
            ?? throw new InvalidOperationException("The user details cannot be retrieved.");

        var result = await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (!result.Succeeded || string.IsNullOrEmpty(result.Principal.GetClaim(Claims.ClientId)))
        {
            return View(
                nameof(Verify),
                new VerifyViewModel
                {
                    Error = "The code is invalid or has expired. Check that you typed it correctly, or start again.",
                }
            );
        }

        var principal = await _signInManager.CreateUserPrincipalAsync(user);

        // the scopes the device asked for, as the user saw them on the page
        principal.SetScopes(result.Principal.GetScopes());
        principal.SetResources(await _scopeManager.ListResourcesAsync(principal.GetScopes()).ToListAsync());

        foreach (var claim in principal.Claims)
        {
            claim.SetDestinations(GetDestinations(claim, principal));
        }

        // OpenIddict marks the user code as approved, so the device's next poll gets the tokens
        return SignIn(
            principal,
            new AuthenticationProperties { RedirectUri = Url.Action(nameof(Verified)) },
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );
    }

    [Authorize, FormValueRequired("submit.Deny")]
    [HttpPost("~/connect/verify"), ValidateAntiForgeryToken]
    public IActionResult VerifyDeny() =>
        Forbid(
            properties: new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(Verified), new { denied = true }),
            },
            authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

    /// <summary>
    /// The page after the verification page: the device has its tokens (or was denied them) and the browser can be closed.
    /// </summary>
    [Authorize, HttpGet("~/connect/verified")]
    public IActionResult Verified(bool denied = false) => View(denied);

    [HttpGet("~/connect/logout"), HttpPost("~/connect/logout")]
    public async Task<IActionResult> Logout()
    {
        // Ask ASP.NET Core Identity to delete the local and external cookies created
        // when the user agent is redirected from the external identity provider
        // after a successful authentication flow (e.g Google or Facebook).
        await _signInManager.SignOutAsync();

        // Returning a SignOutResult will ask OpenIddict to redirect the user agent
        // to the post_logout_redirect_uri specified by the client application or to
        // the RedirectUri specified in the authentication properties if none was set.
        return SignOut(
            authenticationSchemes: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            properties: new AuthenticationProperties { RedirectUri = "/" }
        );
    }

    /// <summary>
    /// The principal of a user's sign-in to a client, with the requested scopes. The user's consent is recorded as a
    /// permanent authorization, so later sign-ins don't ask again; the tokens of the sign-in get an ad-hoc authorization
    /// of their own (created by OpenIddict, as no authorization is attached here). A refresh token used twice revokes
    /// the tokens of its authorization: only those of this sign-in, not the user's other ones, e.g. the CLI on another
    /// computer.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="application">The client application.</param>
    /// <param name="request">The authorization request.</param>
    /// <param name="hasConsent">Whether the user's consent is already recorded.</param>
    private async Task<ClaimsPrincipal> CreateSignInPrincipalAsync(
        UserEntity user,
        object application,
        OpenIddictRequest request,
        bool hasConsent
    )
    {
        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        principal.SetScopes(request.GetScopes());
        principal.SetResources(await _scopeManager.ListResourcesAsync(principal.GetScopes()).ToListAsync());

        if (!hasConsent)
        {
            await _authorizationManager.CreateAsync(
                principal: principal,
                subject: await _userManager.GetUserIdAsync(user),
                client: (await _applicationManager.GetIdAsync(application))!,
                type: AuthorizationTypes.Permanent,
                scopes: principal.GetScopes()
            );
        }

        foreach (var claim in principal.Claims)
        {
            claim.SetDestinations(GetDestinations(claim, principal));
        }

        return principal;
    }

    /// <summary>
    /// The principal of a code or token with the user's current claims: the stored ones are those of when the user
    /// signed in, and a refresh token is renewed on every use, so roles taken away since would otherwise stay in the
    /// tokens. OpenIddict's own claims (scopes, resources, authorization, ...) are kept.
    /// </summary>
    /// <param name="stored">The principal stored in the authorization code, device code or refresh token.</param>
    /// <param name="current">The user's principal as it is now (<c>SignInManager.CreateUserPrincipalAsync</c>).</param>
    public static ClaimsPrincipal WithCurrentUserClaims(ClaimsPrincipal stored, ClaimsPrincipal current)
    {
        var currentIdentity = (ClaimsIdentity)current.Identity!;
        var identity = new ClaimsIdentity(
            currentIdentity.Claims,
            currentIdentity.AuthenticationType,
            currentIdentity.NameClaimType,
            currentIdentity.RoleClaimType
        );
        identity.AddClaims(
            stored.Claims.Where(claim =>
                claim.Type.StartsWith(Claims.Prefixes.Private, StringComparison.Ordinal)
                // the destinations are those of the stored claims; the current claims have their own
                && claim.Type != Claims.Private.ClaimDestinationsMap
            )
        );
        return new ClaimsPrincipal(identity);
    }

    private static IEnumerable<string> GetDestinations(Claim claim, ClaimsPrincipal principal)
    {
        // Note: by default, claims are NOT automatically included in the access and identity tokens.
        // To allow OpenIddict to serialize them, you must attach them a destination, that specifies
        // whether they should be included in access tokens, in identity tokens or in both.

        switch (claim.Type)
        {
            case Claims.Name:
                yield return Destinations.AccessToken;

                if (principal.HasScope(Scopes.Profile))
                    yield return Destinations.IdentityToken;

                yield break;

            case Claims.Email:
                yield return Destinations.AccessToken;

                if (principal.HasScope(Scopes.Email))
                    yield return Destinations.IdentityToken;

                yield break;

            case Claims.Role:
                yield return Destinations.AccessToken;

                if (principal.HasScope(Scopes.Roles))
                    yield return Destinations.IdentityToken;

                yield break;

            // Never include the security stamp in the access and identity tokens, as it's a secret value.
            case "AspNet.Identity.SecurityStamp":
                yield break;

            default:
                yield return Destinations.AccessToken;
                yield break;
        }
    }
}
