using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Credible.Server.Areas.Identity.Pages.Account;
using Credible.Server.Areas.Identity.Pages.Account.Manage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Credible.Server.Tests.Areas.Identity;

/// <summary>
/// The forms of the Identity pages: ASP.NET Core's own validation messages and the properties' names are only in English,
/// so each field needs texts from the resource files.
/// </summary>
public class InputModelsTest
{
    // the fields that are only shown, so they aren't bound
    private static readonly PropertyInfo[] _displayed =
    [
        typeof(EmailModel).GetProperty(nameof(EmailModel.Email))!,
        typeof(IndexModel).GetProperty(nameof(IndexModel.Username))!,
    ];

    private static readonly HashSet<(Type, string)> _notShown =
    [
        // the code of the link in the mail
        (typeof(ResetPasswordModel.InputModel), nameof(ResetPasswordModel.InputModel.Code)),
        (typeof(TwoFactorAuthenticationModel), nameof(TwoFactorAuthenticationModel.Is2faEnabled)),
    ];

    public static IEnumerable<string> Fields() => GetFields().Select(f => $"{f.DeclaringType}.{f.Name}");

    [Test]
    [MethodDataSource(nameof(Fields))]
    public async Task Field_HasTranslatedMessagesAndName(string name)
    {
        var field = GetFields().Single(f => $"{f.DeclaringType}.{f.Name}" == name);

        // DataType only picks the input's type
        var untranslated = field
            .GetCustomAttributes<ValidationAttribute>()
            .Where(a => a is not DataTypeAttribute || a.GetType() != typeof(DataTypeAttribute))
            .Where(a => a.ErrorMessageResourceType == null);
        await Assert.That(untranslated).IsEmpty();

        if (!_notShown.Contains((field.DeclaringType!, field.Name)))
        {
            await Assert.That(field.GetCustomAttribute<DisplayAttribute>()?.ResourceType).IsNotNull();
        }
    }

    [Test]
    public async Task Validation_IsInTheRequestsLanguage()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
        var input = new LoginModel.InputModel { Email = "invalid" };
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);

        await Assert
            .That(results.Select(r => r.ErrorMessage!))
            .IsEquivalentTo(["Geben Sie eine gültige E-Mail-Adresse ein.", "Das Feld „Passwort“ ist erforderlich."]);
    }

    private static IEnumerable<PropertyInfo> GetFields()
    {
        var bound = typeof(LoginModel)
            .Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(PageModel)))
            .SelectMany(t => t.GetProperties().Where(p => p.IsDefined(typeof(BindPropertyAttribute))))
            .ToList();

        // the page's own fields, and those of its form
        return bound
            .Where(p => p.PropertyType.Assembly != typeof(LoginModel).Assembly)
            .Concat(
                bound
                    .Select(p => p.PropertyType)
                    .Where(t => t.Assembly == typeof(LoginModel).Assembly)
                    .Distinct()
                    .SelectMany(t => t.GetProperties())
            )
            .Concat(_displayed);
    }
}
