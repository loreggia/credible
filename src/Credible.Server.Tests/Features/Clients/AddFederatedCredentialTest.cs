using Credible.Server.Authentication;
using Credible.Server.Features.Clients;
using Credible.Shared;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using static Credible.Server.Tests.Features.Clients.FederatedCredentialTestData;

namespace Credible.Server.Tests.Features.Clients;

public class AddFederatedCredentialTest : FeatureTest<AddFederatedCredential.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    protected override bool UseAuditInterceptor => true;

    private const string EntraIssuer = "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/v2.0";
    private const string TeamCityIssuer = "https://teamcity.example.com/app/oidc-jwt";

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        // Azure DevOps newer connections issue their tokens from the Entra ID tenant
        services.Configure<AuthenticationOptions>(options => options.FederatedIssuers["AzureEntra"] = EntraIssuer);
        // a self-hosted issuer, which has no default
        services.Configure<AuthenticationOptions>(options => options.FederatedIssuers["TeamCity"] = TeamCityIssuer);
    }

    [Test]
    public async Task Add_StoresTheCredential()
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        var info = await Handler.HandleAsync(
            GitHub(clientId, claimConditions: new Dictionary<string, string> { [" environment "] = " prod " })
        );

        await Assert.That(info.Uid).IsNotEqualTo(Guid.Empty);
        await Assert.That(info.Issuer).IsEqualTo(GitHubIssuer);
        await Assert.That(info.Subject).IsEqualTo(MainSubject);
        await Assert.That(info.ClaimConditions["environment"]).IsEqualTo("prod");
        await Assert.That(info.LastUsedAt).IsNull();

        var stored = await DbContext.FederatedCredentials.AsNoTracking().SingleAsync();
        await Assert.That(stored.Name).IsEqualTo("Main branch");
        await Assert.That(stored.ClaimConditions).ContainsKey("environment");
        await Assert
            .That(await DbContext.Audit.AnyAsync(a => a.Table == "FederatedCredential" && a.Type == "Create"))
            .IsTrue();
    }

    [Test]
    public async Task Add_WithoutSubject_ButWithConditions_IsAccepted()
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        var info = await Handler.HandleAsync(
            GitHub(
                clientId,
                subject: "",
                claimConditions: new Dictionary<string, string> { ["repository"] = "org/repo" }
            )
        );

        await Assert.That(info.Subject).IsNull();
    }

    [Test]
    public async Task Add_TheSameValuesTwice_IsAConflict()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        await Handler.HandleAsync(GitHub(clientId));

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(GitHub(clientId, name: "Again")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Add_TheSameValues_ToAnotherClient_IsAccepted()
    {
        var first = await CreateClientAsync(ServiceProvider, "First");
        var second = await CreateClientAsync(ServiceProvider, "Second");

        await Handler.HandleAsync(GitHub(first));
        await Handler.HandleAsync(GitHub(second));

        await Assert.That(await DbContext.FederatedCredentials.CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task Add_ToUnknownOrOwnClient_IsNotFound()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(GitHub("unknown")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(GitHub(SharedGlobals.CliClientId)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Add_WithoutWritePermission_IsForbidden()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        UseNormalUser(Guid.NewGuid());
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Read);

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(GitHub(clientId)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    [Arguments("https://evil.example.com")]
    [Arguments("http://token.actions.githubusercontent.com")]
    [Arguments("https://vstoken.dev.azure.com/org/extra")]
    [Arguments("https://vstoken.dev.azure.com/*")]
    public async Task Add_WithAnIssuerThatIsNotAllowed_IsInvalid(string issuer)
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId, issuer: issuer)));
    }

    [Test]
    public async Task Add_WithAnAzureDevOpsOrganization_IsAccepted()
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        var info = await Handler.HandleAsync(
            GitHub(
                clientId,
                subject: "sc://org/project/connection",
                issuer: "https://vstoken.dev.azure.com/3a4b0c1d-0000-0000-0000-000000000000"
            ) with
            {
                Provider = FederatedProvider.AzureDevOps,
            }
        );

        await Assert.That(info.Issuer).StartsWith("https://vstoken.dev.azure.com/");
    }

    [Test]
    public async Task Add_WithAnEntraIssuer_IsAccepted()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        const string subject =
            "/eid1/c/pub/t/abc/a/def/sc/0f4b5e6a-1111-2222-3333-444444444444/7c8d9e0f-aaaa-bbbb-cccc-dddddddddddd";

        var info = await Handler.HandleAsync(
            GitHub(clientId, subject: subject, issuer: EntraIssuer) with
            {
                Provider = FederatedProvider.AzureDevOps,
                Audience = "api://AzureADTokenExchange",
            }
        );

        await Assert.That(info.Issuer).IsEqualTo(EntraIssuer);
        await Assert.That(info.Subject).IsEqualTo(subject);
    }

    [Test]
    [Arguments("{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}:*", true)]
    [Arguments("{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}:{bd715740-c970-486b-b68a-b421ec2a1f8b}:*", true)]
    [Arguments("{1de4*}:*", false)]
    [Arguments("*:{bd715740-c970-486b-b68a-b421ec2a1f8b}:*", false)]
    [Arguments("1de489be-ce6a-42a0-a8c8-eadbf1174ac7:*", false)]
    public async Task Add_ABitbucketSubject_MustStartWithTheRepository(string subject, bool accepted)
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        var request = GitHub(
            clientId,
            subject: subject,
            issuer: "https://api.bitbucket.org/2.0/workspaces/acme/pipelines-config/identity/oidc"
        ) with
        {
            Provider = FederatedProvider.Bitbucket,
        };

        if (accepted)
        {
            await Assert.That((await Handler.HandleAsync(request)).Subject).IsEqualTo(subject);
        }
        else
        {
            await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(request));
        }
    }

    [Test]
    [Arguments("*:bt32", true)]
    [Arguments("*:project32:*", true)]
    [Arguments("_Root:*", true)]
    [Arguments("_Root:project31:project32:bt32", true)]
    [Arguments("*project32*", false)]
    [Arguments("*:bt3*", false)]
    [Arguments("*:project32::*", false)]
    public async Task Add_ATeamCitySubject_HasWholeIdsOrWildcards(string subject, bool accepted)
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        var request = GitHub(clientId, subject: subject, issuer: TeamCityIssuer) with
        {
            Provider = FederatedProvider.TeamCity,
        };

        if (accepted)
        {
            await Assert.That((await Handler.HandleAsync(request)).Subject).IsEqualTo(subject);
        }
        else
        {
            await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(request));
        }
    }

    [Test]
    public async Task Validation()
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        // neither a subject nor conditions
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId, subject: " ")));
        // a bare wildcard would trust every pipeline of the issuer
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId, subject: "*")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId, subject: "**")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(GitHub(clientId, name: "")));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(GitHub(clientId) with { Audience = "" })
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(GitHub(clientId) with { Uid = Guid.NewGuid() })
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(GitHub(clientId, claimConditions: new Dictionary<string, string> { ["ref"] = "" }))
        );

        // a bare wildcard is fine when conditions narrow it (generic: a GitHub subject must name the owner)
        await Handler.HandleAsync(
            GitHub(
                clientId,
                subject: "*",
                claimConditions: new Dictionary<string, string> { ["repository"] = "org/repo" }
            ) with
            {
                Provider = FederatedProvider.Generic,
            }
        );
    }

    [Test]
    [Arguments("repository", "*")]
    [Arguments("repository", " ** ")]
    [Arguments("iss", GitHubIssuer)]
    [Arguments("aud", Audience)]
    [Arguments("sub", "*")]
    [Arguments("exp", "1")]
    public async Task Add_WithAConditionThatMatchesEveryToken_IsInvalid(string claim, string value)
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(
                GitHub(clientId, subject: "", claimConditions: new Dictionary<string, string> { [claim] = value })
            )
        );
    }

    [Test]
    public async Task Add_WithTheSameClaimTwice_IsInvalid()
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(
                GitHub(clientId, claimConditions: new Dictionary<string, string> { ["ref"] = "main", ["ref "] = "dev" })
            )
        );
    }

    [Test]
    [Arguments(FederatedProvider.GitHub, "repo:*")]
    [Arguments(FederatedProvider.GitHub, "repo:org*")]
    [Arguments(FederatedProvider.GitHub, "repo:org*/repo:ref:refs/heads/main")]
    [Arguments(FederatedProvider.GitHub, "org/repo:ref:refs/heads/main")]
    [Arguments(FederatedProvider.GitLab, "project_path:*")]
    [Arguments(FederatedProvider.AzureDevOps, "sc://*/project/connection")]
    [Arguments(FederatedProvider.AzureDevOps, "/eid1/c/pub/t/abc/a/def/sc/*")]
    public async Task Add_WithAWildcardOwner_IsInvalid(FederatedProvider provider, string subject)
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(GitHub(clientId, subject: subject) with { Provider = provider })
        );
    }

    [Test]
    [Arguments(FederatedProvider.GitHub, "repo:org/*")]
    [Arguments(FederatedProvider.GitHub, "repo:org@123/repo@456:ref:refs/heads/main")]
    [Arguments(FederatedProvider.GitLab, "project_path:group/*:ref_type:branch:ref:main")]
    [Arguments(FederatedProvider.Generic, "pipeline:*")]
    public async Task Add_WithALiteralOwner_IsAccepted(FederatedProvider provider, string subject)
    {
        var clientId = await CreateClientAsync(ServiceProvider);

        var info = await Handler.HandleAsync(GitHub(clientId, subject: subject) with { Provider = provider });

        await Assert.That(info.Subject).IsEqualTo(subject);
    }

    [Test]
    public async Task Add_ValuesThatDifferOnlyInCase_AreNotDuplicates()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        await Handler.HandleAsync(GitHub(clientId, subject: "repo:Org/repo:ref:refs/heads/main"));

        var info = await Handler.HandleAsync(GitHub(clientId, subject: "repo:org/repo:ref:refs/heads/main"));

        await Assert.That(info.Subject).IsEqualTo("repo:org/repo:ref:refs/heads/main");
    }
}
