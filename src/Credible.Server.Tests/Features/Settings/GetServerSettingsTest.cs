using Credible.Server.Authentication;
using Credible.Server.Features.Settings;
using Microsoft.Extensions.Options;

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
            Options.Create(new AuthenticationOptions { AllowRegistration = allowRegistration })
        );

        var response = await handler.HandleAsync();

        await Assert.That(response.RegistrationEnabled).IsEqualTo(allowRegistration);
    }

    [Test]
    public async Task SettingsController_AllowsAnonymousAccess()
    {
        var attributes = typeof(SettingsController).GetCustomAttributes(
            typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute),
            inherit: true
        );

        await Assert.That(attributes).IsNotEmpty();
    }
}
