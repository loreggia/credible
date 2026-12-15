using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Tests.Pages.Clients;

public class FederatedCredentialFormTest
{
    private static readonly FederationSettings Settings = new(
        new Dictionary<string, string> { ["GitLab"] = "https://gitlab.example.com" },
        "https://credible.example.com/"
    );

    [Test]
    [Arguments(GitHubRunKind.Branch, "main", "repo:acme/web:ref:refs/heads/main")]
    [Arguments(GitHubRunKind.Tag, "v1.0.0", "repo:acme/web:ref:refs/tags/v1.0.0")]
    [Arguments(GitHubRunKind.Environment, "production", "repo:acme/web:environment:production")]
    [Arguments(GitHubRunKind.PullRequest, "", "repo:acme/web:pull_request")]
    public async Task GitHub_BuildsTheSubject(GitHubRunKind kind, string reference, string subject)
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Repository = " acme/web ";
        form.GitHubKind = kind;
        form.Ref = reference;

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Issuer).IsEqualTo(FederatedCredentialForm.GitHubIssuer);
        await Assert.That(request.Audience).IsEqualTo("https://credible.example.com/");
        await Assert.That(request.Subject).IsEqualTo(subject);
        await Assert.That(FederatedCredentialForm.From(Info(request)).EffectiveSubject).IsEqualTo(subject);
    }

    [Test]
    public async Task GitLab_UsesTheServersInstance()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.GitLab;
        form.ProjectPath = "group/app";
        form.IsTag = true;
        form.Ref = "v2";

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Issuer).IsEqualTo("https://gitlab.example.com");
        await Assert.That(request.Subject).IsEqualTo("project_path:group/app:ref_type:tag:ref:v2");

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.CustomSubject).IsFalse();
        await Assert.That(edited.ProjectPath).IsEqualTo("group/app");
        await Assert.That(edited.IsTag).IsTrue();
    }

    [Test]
    public async Task AzureDevOps_HasItsOwnIssuerAndAudience()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.AzureDevOps;
        form.OrganizationId = "0f4b5e6a-1111-2222-3333-444444444444";
        form.Organization = "acme";
        form.Project = "Web";
        form.ServiceConnection = "credible";

        var request = form.ToRequest("client-1", null);

        await Assert
            .That(request.Issuer)
            .IsEqualTo("https://vstoken.dev.azure.com/0f4b5e6a-1111-2222-3333-444444444444");
        await Assert.That(request.Audience).IsEqualTo("api://AzureADTokenExchange");
        await Assert.That(request.Subject).IsEqualTo("sc://acme/Web/credible");

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.OrganizationId).IsEqualTo("0f4b5e6a-1111-2222-3333-444444444444");
        await Assert.That(edited.ServiceConnection).IsEqualTo("credible");
    }

    [Test]
    public async Task Generic_SendsTheConditions_WithoutEmptyOnes()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.Generic;
        form.Issuer = "https://ci.example.com";
        form.ClaimConditions = [new() { Name = "project", Value = "web" }, new() { Name = " ", Value = "ignored" }];

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Subject).IsNull();
        await Assert
            .That(request.ClaimConditions!)
            .IsEquivalentTo(new Dictionary<string, string> { ["project"] = "web" });
    }

    [Test]
    public async Task AWildcardSubject_IsShownAsWritten()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.CustomSubject = true;
        form.Subject = "repo:acme/web:*";

        var edited = FederatedCredentialForm.From(Info(form.ToRequest("client-1", null)));

        await Assert.That(edited.CustomSubject).IsTrue();
        await Assert.That(edited.EffectiveSubject).IsEqualTo("repo:acme/web:*");
    }

    private static FederatedCredentialInfo Info(SaveFederatedCredentialRequest request) =>
        new(
            Guid.NewGuid(),
            request.Name,
            request.Provider,
            request.Issuer,
            request.Audience,
            request.Subject,
            request.ClaimConditions ?? new Dictionary<string, string>(),
            null
        );
}
