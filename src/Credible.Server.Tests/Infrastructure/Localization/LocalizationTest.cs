using System.Globalization;
using System.Security.Claims;
using Credible.Server.Infrastructure.Localization;
using Credible.Server.Tests.Features;
using Credible.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Infrastructure.Localization;

public class LocalizationTest : FeatureTest
{
    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);

        services.AddCredibleLocalization();
    }

    [Test]
    public async Task Request_WithCookie_UsesItsLanguageInTheBrowsersRegion()
    {
        var context = CreateContext("de", "de-CH,de;q=0.9");

        var (culture, uiCulture) = await RunRequestAsync(context);

        await Assert.That(culture).IsEqualTo("de-CH");
        await Assert.That(uiCulture).IsEqualTo("de-CH");
    }

    [Test]
    public async Task Request_WithoutCookie_UsesTheBrowsersLanguage()
    {
        var (culture, uiCulture) = await RunRequestAsync(CreateContext(null, "de-CH,de;q=0.9"));

        await Assert.That(culture).IsEqualTo("de-CH");
        await Assert.That(uiCulture).IsEqualTo("de-CH");
    }

    [Test]
    [Arguments(null)]
    [Arguments("eo")]
    [Arguments("c=")]
    public async Task Request_WithoutASupportedLanguage_IsInEnglish(string? cookieLanguage)
    {
        var (culture, uiCulture) = await RunRequestAsync(CreateContext(cookieLanguage, null));

        await Assert.That(culture).IsEqualTo("en-US");
        await Assert.That(uiCulture).IsEqualTo("en-US");
    }

    [Test]
    public async Task SignIn_SetsTheAccountsLanguage()
    {
        var user = await EnsureUserAsync();
        user.Language = "de";
        await DbContext.SaveChangesAsync();
        var context = CreateContext("en", null);

        await SignInAsync(context, user.Uid);

        // the cookie as the browser sends it back
        var cookie = context.Response.Headers.SetCookie.Single()!;
        var next = CreateContext(null, null);
        next.Request.Headers.Cookie = cookie.Split(';')[0];
        await Assert.That(LanguageCookie.Read(next.Request)).IsEqualTo("de");
        await Assert.That(cookie).DoesNotContain("httponly");
    }

    [Test]
    [Arguments("de", "de")]
    // the browser's own language isn't a choice
    [Arguments(null, null)]
    [Arguments("eo", null)]
    public async Task SignIn_WithoutALanguageOnTheAccount_SavesTheOneChosenInTheBrowser(
        string? cookieLanguage,
        string? expected
    )
    {
        var user = await EnsureUserAsync();
        var context = CreateContext(cookieLanguage, "de-CH");

        await SignInAsync(context, user.Uid);

        await Assert.That(context.Response.Headers.SetCookie).IsEmpty();
        var language = await DbContext
            .Users.AsNoTracking()
            .Where(u => u.Uid == user.Uid)
            .Select(u => u.Language)
            .SingleAsync();
        await Assert.That(language).IsEqualTo(expected);
    }

    private DefaultHttpContext CreateContext(string? cookieLanguage, string? acceptLanguage)
    {
        var context = new DefaultHttpContext { RequestServices = ServiceProvider };
        if (cookieLanguage != null)
        {
            var value = Uri.EscapeDataString($"c={cookieLanguage}|uic={cookieLanguage}");
            context.Request.Headers.Cookie = $"{LanguageCookie.Name}={value}";
        }

        context.Request.Headers.AcceptLanguage = acceptLanguage;
        return context;
    }

    private async Task<(string Culture, string UiCulture)> RunRequestAsync(HttpContext context)
    {
        var result = ("", "");
        var middleware = new RequestLocalizationMiddleware(
            _ =>
            {
                result = (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);
                return Task.CompletedTask;
            },
            ServiceProvider.GetRequiredService<IOptions<RequestLocalizationOptions>>(),
            ServiceProvider.GetRequiredService<ILoggerFactory>()
        );
        await middleware.Invoke(context);
        return result;
    }

    private async Task SignInAsync(HttpContext context, Guid userUid)
    {
        var options = ServiceProvider
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(SharedGlobals.ClaimTypes.Uid, userUid.ToString("D"))])
        );
        var scheme = new AuthenticationScheme(
            IdentityConstants.ApplicationScheme,
            null,
            typeof(CookieAuthenticationHandler)
        );
        await options.Events.SignedIn(
            new CookieSignedInContext(context, scheme, principal, new AuthenticationProperties(), options)
        );
    }
}
