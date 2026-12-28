using System.Globalization;

namespace Credible.Tests.Common;

/// <summary>
/// The culture of the tests, which check the English texts.
/// </summary>
public static class TestCulture
{
    /// <summary>
    /// Runs the tests in English, whatever the machine's language is. Call it from a module initializer of the test
    /// project.
    /// </summary>
    public static void UseEnglish()
    {
        var culture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
