using Credible.Server.Authentication;
using Credible.Server.Features.Clients;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Clients;

public class GetFederationSettingsTest : FeatureTest<GetFederationSettings.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Read)];

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.Configure<AuthenticationOptions>(options =>
        {
            options.Authority = "https://credible.test";
            options.FederatedIssuers["GitLab"] = "";
            options.FederatedIssuers["MyGitLab"] = "https://gitlab.example.com";
        });
    }

    [Test]
    public async Task Get_ListsTheAllowedIssuers_AndTheServersIssuerAsAudience()
    {
        var settings = await Handler.HandleAsync();

        await Assert.That(settings.DefaultAudience).IsEqualTo("https://credible.test/");
        await Assert.That(settings.Issuers.Keys).IsEquivalentTo(["GitHub", "AzureDevOps", "Bitbucket", "MyGitLab"]);
        await Assert.That(settings.Issuers["MyGitLab"]).IsEqualTo("https://gitlab.example.com");
    }

    [Test]
    public async Task Get_WithoutPermission_IsForbidden()
    {
        UseNormalUser(Guid.NewGuid());

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync())
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }
}
