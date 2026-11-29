using Credible.Server.Authentication;
using Credible.Server.Features.Settings;

namespace Credible.Server.Tests.Features.Settings;

public class GetServerSettingsTest
{
    [Test]
    public async Task RegistrationIsOffByDefault()
    {
        var options = new AuthenticationOptions();

        await Assert.That(options.AllowRegistration).IsFalse();
        await Assert.That(options.AzureAd.AllowRegistration).IsTrue();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ReturnsWhetherRegistrationIsEnabled(bool allowRegistration)
    {
        var handler = new GetServerSettings.Handler(
            new TestOptions<AuthenticationOptions>(new AuthenticationOptions { AllowRegistration = allowRegistration })
        );

        var response = await handler.HandleAsync();

        await Assert.That(response.RegistrationEnabled).IsEqualTo(allowRegistration);
    }

    [Test]
    public async Task SettingsController_AllowsAnonymousAccessToThePublicSettings()
    {
        var attributes = typeof(SettingsController)
            .GetMethod(nameof(SettingsController.GetAsync))!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), inherit: true);

        await Assert.That(attributes).IsNotEmpty();

        // not to the runtime settings
        var runtime = typeof(SettingsController)
            .GetMethod(nameof(SettingsController.GetRuntimeAsync))!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), inherit: true);
        await Assert.That(runtime).IsEmpty();
        await Assert
            .That(
                typeof(SettingsController).GetCustomAttributes(
                    typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute),
                    inherit: true
                )
            )
            .IsEmpty();
    }
}
