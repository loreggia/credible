using System.Globalization;
using System.Reflection;
using Credible.Server.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Tests.Authentication;

public class LocalizedIdentityErrorDescriberTest
{
    public static IEnumerable<string> Errors() =>
        typeof(IdentityErrorDescriber)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.ReturnType == typeof(IdentityError))
            .Select(m => m.Name);

    [Test]
    [MethodDataSource(nameof(Errors))]
    public async Task EveryError_IsTranslated_AndKeepsItsCode(string name)
    {
        var english = Describe(new LocalizedIdentityErrorDescriber(), name);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        var german = Describe(new LocalizedIdentityErrorDescriber(), name);

        await Assert.That(german.Code).IsEqualTo(Describe(new IdentityErrorDescriber(), name).Code);
        await Assert.That(german.Description).IsNotEqualTo(english.Description);
    }

    [Test]
    public async Task Error_HasItsValue()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");

        var error = new LocalizedIdentityErrorDescriber().DuplicateEmail("a@example.com");

        await Assert.That(error.Description).IsEqualTo("Die E-Mail-Adresse „a@example.com“ ist bereits vergeben.");
    }

    private static IdentityError Describe(IdentityErrorDescriber describer, string name)
    {
        var method = describer.GetType().GetMethod(name)!;
        var arguments = method.GetParameters().Select(p => p.ParameterType == typeof(int) ? (object)8 : "value");
        return (IdentityError)method.Invoke(describer, [.. arguments])!;
    }
}
