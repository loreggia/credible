using System.Globalization;
using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Tests.Features;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;

namespace Credible.Server.Tests.Infrastructure;

/// <summary>
/// The errors of the API are in the language of the request: ours, and those of FluentValidation's own rules.
/// </summary>
public class ErrorMessagesTest : FeatureTest<CreateEnvironment.Handler>
{
    [Test]
    public async Task Error_IsTranslated()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-CH");
        UseNormalUser();

        var ex = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new CreateEnvironmentRequest("staging", null))
        );

        await Assert
            .That(ex!.Message)
            .IsEqualTo("Dafür ist die Berechtigung „Schreiben“ für „Umgebungen“ erforderlich.");
    }

    [Test]
    public async Task ErrorWithoutAMessage_IsTranslated()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-CH");
        await Assert.That(ApiException.NotFound().Message).IsEqualTo("Nicht gefunden");
    }

    [Test]
    public async Task ValidationErrors_AreTranslated()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-CH");
        UseAdminUser();
        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();

        var ours = await Assert.ThrowsAsync<ValidationException>(() =>
            createFolder.HandleAsync(new CreateFolderRequest("a/b", null, null))
        );
        var builtIn = await Assert.ThrowsAsync<ValidationException>(() =>
            createFolder.HandleAsync(new CreateFolderRequest(new string('a', 256), null, null))
        );

        await Assert
            .That(ours!.Errors.Single().ErrorMessage)
            .IsEqualTo("Ein Ordnername darf weder „/“ noch „\\“ enthalten.");
        await Assert.That(builtIn!.Errors.Single().ErrorMessage).Contains("255").And.Contains("Zeichen");
    }
}
