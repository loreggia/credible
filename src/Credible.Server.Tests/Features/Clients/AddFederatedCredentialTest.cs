using Credible.Server.Features.Clients;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using static Credible.Server.Tests.Features.Clients.FederatedCredentialTestData;

namespace Credible.Server.Tests.Features.Clients;

public class AddFederatedCredentialTest : FeatureTest<AddFederatedCredential.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    protected override bool UseAuditInterceptor => true;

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
            )
        );

        await Assert.That(info.Issuer).StartsWith("https://vstoken.dev.azure.com/");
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

        // a bare wildcard is fine when conditions narrow it
        await Handler.HandleAsync(
            GitHub(
                clientId,
                subject: "*",
                claimConditions: new Dictionary<string, string> { ["repository"] = "org/repo" }
            )
        );
    }
}
