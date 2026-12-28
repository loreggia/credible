using Credible.Shared;
using Microsoft.AspNetCore.Localization;

namespace Credible.Server.Infrastructure.Localization;

/// <summary>
/// The cookie with the language chosen in this browser, in ASP.NET Core's format. The server's pages and the UI's
/// <c>Culture.ts</c> both read and write it, so scripts can access it.
/// </summary>
public static class LanguageCookie
{
    public static string Name => CookieRequestCultureProvider.DefaultCookieName;

    /// <summary>
    /// The chosen language, or null if there is none or it isn't supported.
    /// </summary>
    /// <param name="request">The request.</param>
    public static string? Read(HttpRequest request)
    {
        var value = request.Cookies[Name];
        var language =
            value == null
                ? null
                : CookieRequestCultureProvider.ParseCookieValue(value)?.UICultures.FirstOrDefault().Value;
        return Languages.Supported.Contains(language) ? language : null;
    }

    /// <summary>
    /// Sets the chosen language.
    /// </summary>
    /// <param name="context">The HTTP context of the response.</param>
    /// <param name="language">One of <see cref="Languages.Supported"/>.</param>
    public static void Write(HttpContext context, string language)
    {
        context.Response.Cookies.Append(
            Name,
            CookieRequestCultureProvider.MakeCookieValue(
                new Microsoft.AspNetCore.Localization.RequestCulture(language)
            ),
            new CookieOptions
            {
                IsEssential = true,
                MaxAge = TimeSpan.FromDays(365),
                Path = "/",
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps,
            }
        );
    }

    /// <summary>
    /// Removes the chosen language, so the browser's is used.
    /// </summary>
    /// <param name="context">The HTTP context of the response.</param>
    public static void Delete(HttpContext context) =>
        context.Response.Cookies.Delete(Name, new CookieOptions { Path = "/" });
}
