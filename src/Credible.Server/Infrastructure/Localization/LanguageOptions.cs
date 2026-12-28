using Credible.Shared;

namespace Credible.Server.Infrastructure.Localization;

/// <summary>
/// The language settings.
/// </summary>
public class LanguageOptions
{
    public const string Section = "Credible:Localization";

    /// <summary>
    /// The language of mails to recipients who haven't chosen one, unless they ask for the mail themselves: then it's
    /// the language of the page. One of <see cref="Languages.Supported"/>.
    /// </summary>
    public string DefaultLanguage { get; set; } = Languages.Default;
}
