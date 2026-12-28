using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure.Localization;
using Credible.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Areas.Identity.Pages;

/// <summary>
/// Chooses the language, from the menu in the header of the Identity pages: in this browser, and on the account if
/// signed in. The admin UI's <c>LanguageSelector</c> does the same.
/// </summary>
[AllowAnonymous]
public class LanguageModel : PageModel
{
    private readonly ApplicationDbContext _dbContext;

    public LanguageModel(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// The page is only posted to.
    /// </summary>
    public IActionResult OnGet() => LocalRedirect("~/");

    /// <summary>
    /// Chooses the language and goes back to the page.
    /// </summary>
    /// <param name="language">One of <see cref="Languages.Supported"/>, or null for the browser's language.</param>
    /// <param name="returnUrl">The page the language was chosen on.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async Task<IActionResult> OnPostAsync(
        string? language,
        string? returnUrl,
        CancellationToken cancellationToken
    )
    {
        if (language != null && !Languages.Supported.Contains(language))
        {
            return BadRequest();
        }

        if (User.GetUid() is { } uid)
        {
            var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Uid == uid, cancellationToken);
            if (user != null)
            {
                user.Language = language;
                await _dbContext.SaveChangesAsync(CancellationToken.None);
            }
        }

        if (language == null)
        {
            LanguageCookie.Delete(HttpContext);
        }
        else
        {
            LanguageCookie.Write(HttpContext, language);
        }

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "~/");
    }
}
