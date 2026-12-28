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
    /// Sets the language of the requests, see <see cref="RequestCulture"/>, and brings the account's and the
    /// browser's language together when a user signs in. Everything outside of a request (logs, jobs) is in English,
    /// whatever the machine's language is, except mails (<see cref="Email.EmailRenderer"/>).
    /// </summary>
    /// <param name="services">The services; the Identity cookies must have been added.</param>
    public static IServiceCollection AddCredibleLocalization(this IServiceCollection services)
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(Languages.Default);

        services
            .AddOptions<LanguageOptions>()
            .BindConfiguration(LanguageOptions.Section)
            .Validate(
                o => Languages.Supported.Contains(o.DefaultLanguage),
                $"{LanguageOptions.Section}:{nameof(LanguageOptions.DefaultLanguage)} must be one of: "
                    + $"{string.Join(", ", Languages.Supported)}."
            )
            .ValidateOnStart();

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
                                .Pick(LanguageCookie.Read(context.Request), context.Request.Headers.AcceptLanguage)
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
                await SyncLanguageAsync(context.HttpContext, dbContext, uid);
            }
        );

        return services;
    }

    /// <summary>
    /// Sets the browser's language to the account's, or if the account has none, the account's to the one chosen in the
    /// browser, e.g. on the login page.
    /// </summary>
    /// <param name="context">The HTTP context of the sign-in.</param>
    /// <param name="dbContext">The database context.</param>
    /// <param name="userUid">The user who signed in.</param>
    internal static async Task SyncLanguageAsync(HttpContext context, ApplicationDbContext dbContext, Guid userUid)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Uid == userUid, context.RequestAborted);
        if (user == null)
        {
            return;
        }

        if (Languages.Supported.Contains(user.Language))
        {
            LanguageCookie.Write(context, user.Language!);
        }
        else if (LanguageCookie.Read(context.Request) is { } chosen)
        {
            user.Language = chosen;
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }
}
