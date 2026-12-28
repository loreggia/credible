using System.Security.Claims;
using Credible.Server.Areas.Identity.Pages;
using Credible.Server.Infrastructure.Localization;
using Credible.Server.Tests.Features;
using Credible.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Areas.Identity;

public class LanguageModelTest : FeatureTest
{
    [Test]
    public async Task SignedOut_ChoosesInTheBrowser_AndGoesBack()
    {
        var model = CreateModel(null);

        var result = await model.OnPostAsync("de", "/Identity/Account/Login?returnUrl=%2F", default);

        await Assert.That(((LocalRedirectResult)result).Url).IsEqualTo("/Identity/Account/Login?returnUrl=%2F");
        await Assert.That(model.Response.Headers.SetCookie.Single()!).StartsWith($"{LanguageCookie.Name}=c%3Dde");
    }

    [Test]
    public async Task SignedIn_ChoosesOnTheAccountToo()
    {
        var user = await EnsureUserAsync();

        await CreateModel(user.Uid).OnPostAsync("de", "/", default);
        await Assert.That(await GetLanguageAsync(user.Uid)).IsEqualTo("de");

        var model = CreateModel(user.Uid);
        await model.OnPostAsync(null, "/", default);
        await Assert.That(await GetLanguageAsync(user.Uid)).IsNull();
        await Assert.That(model.Response.Headers.SetCookie.Single()!).Contains("expires=Thu, 01 Jan 1970");
    }

    [Test]
    public async Task UnsupportedLanguage_IsRefused()
    {
        var model = CreateModel(null);

        await Assert.That(await model.OnPostAsync("eo", "/", default)).IsTypeOf<BadRequestResult>();
        await Assert.That(model.Response.Headers.SetCookie).IsEmpty();
    }

    [Test]
    [Arguments("https://evil.example.com/")]
    [Arguments("//evil.example.com/")]
    [Arguments(null)]
    public async Task ReturnUrl_ThatIsntLocal_IsIgnored(string? returnUrl)
    {
        var result = await CreateModel(null).OnPostAsync("de", returnUrl, default);

        await Assert.That(((LocalRedirectResult)result).Url).IsEqualTo("~/");
    }

    private LanguageModel CreateModel(Guid? userUid)
    {
        var context = new DefaultHttpContext { RequestServices = ServiceProvider };
        if (userUid is { } uid)
        {
            context.User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(SharedGlobals.ClaimTypes.Uid, uid.ToString("D"))])
            );
        }

        var actionContext = new ActionContext(context, new RouteData(), new ActionDescriptor());
        return new LanguageModel(DbContext)
        {
            PageContext = new PageContext { HttpContext = context },
            Url = new UrlHelper(actionContext),
        };
    }

    private Task<string?> GetLanguageAsync(Guid userUid) =>
        DbContext.Users.AsNoTracking().Where(u => u.Uid == userUid).Select(u => u.Language).SingleAsync();
}
