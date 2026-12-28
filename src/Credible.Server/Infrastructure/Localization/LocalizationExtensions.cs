using System.Globalization;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Shared;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Infrastructure.Localization;

public static class LocalizationExtensions
{
    /// <summary>
    /// Sets the language of the requests, see <see cref="RequestCulture"/>, and applies the account's language when a
    /// user signs in. Everything outside of a request (logs, jobs) is in English, whatever the machine's language is.
    /// </summary>
    /// <param name="services">The services; the Identity cookies must have been added.</param>
    public static IServiceCollection AddCredibleLocalization(this IServiceCollection services)
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(Languages.Default);

        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.DefaultRequestCulture = new(RequestCulture.Default);
            options.SupportedCultures = [.. RequestCulture.SupportedCultures];
            options.SupportedUICultures = options.SupportedCultures;
            options.RequestCultureProviders =
            [
                new CustomRequestCultureProvider(context =>
                    Task.FromResult<ProviderCultureResult?>(
                        new ProviderCultureResult(
                            RequestCulture
                                .Pick(
                                    LanguageCookie.Read(context.Request),
                                    context.Request.Headers.AcceptLanguage,
                                    Languages.IsSelectionEnabled
                                )
                                .Name
                        )
                    )
                ),
            ];
        });

        // every way to sign in (password, second factor, external login) ends in this cookie
        services.ConfigureApplicationCookie(options =>
            options.Events.OnSignedIn = async context =>
            {
                if (context.Principal?.GetUid() is not { } uid)
                {
                    return;
                }

                var dbContext = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                await ApplyAccountLanguageAsync(context.HttpContext, dbContext, uid);
            }
        );

        return services;
    }

    /// <summary>
    /// Sets the browser's language to the account's. An account without one leaves the browser's as it is.
    /// </summary>
    /// <param name="context">The HTTP context of the sign-in.</param>
    /// <param name="dbContext">The database context.</param>
    /// <param name="userUid">The user who signed in.</param>
    internal static async Task ApplyAccountLanguageAsync(
        HttpContext context,
        ApplicationDbContext dbContext,
        Guid userUid
    )
    {
        var language = await dbContext
            .Users.Where(u => u.Uid == userUid)
            .Select(u => u.Language)
            .FirstOrDefaultAsync(context.RequestAborted);
        if (Languages.Supported.Contains(language))
        {
            LanguageCookie.Write(context, language!);
        }
    }
}
