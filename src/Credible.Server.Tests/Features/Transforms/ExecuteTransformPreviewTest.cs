using Credible.Server.Features.Environments;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.Extensions.Configuration;
using PreviewStep = Credible.Shared.Models.Transforms.ExecuteTransformPreviewRequest.TransformPreviewStep;

namespace Credible.Server.Tests.Features.Transforms;

public class ExecuteTransformPreviewTest : FeatureTest<ExecuteTransformPreview.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
    }

    [Test]
    public async Task Preview_RunsStepsInOrder_WithoutSaving()
    {
        var response = await Handler.HandleAsync(
            new ExecuteTransformPreviewRequest(
                "a",
                [
                    new PreviewStep("Text", new Dictionary<string, string?> { ["Expression"] = "a", ["Value"] = "b" }),
                    new PreviewStep("Text", new Dictionary<string, string?> { ["Expression"] = "b", ["Value"] = "c" }),
                ]
            )
        );

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo("c");
        await Assert.That(DbContext.Transforms.Count()).IsEqualTo(0);
    }

    [Test]
    public async Task Preview_DoesNotResolveSecretPlaceholders_UnlessAsked()
    {
        var response = await Handler.HandleAsync(new ExecuteTransformPreviewRequest("${secret:Apps/Password}", []));

        await Assert.That(response.Output).IsEqualTo("${secret:Apps/Password}");
    }

    [Test]
    public async Task Preview_ReplaceSecrets_InTheEnvironment_RelativeToTheFolder()
    {
        var apps = await ServiceProvider.EnsureFolderAsync("Apps");
        await GrantAreaAsync(PermissionArea.Environments, PermissionLevel.Write);
        var environment = await ServiceProvider
            .GetRequiredService<CreateEnvironment.Handler>()
            .HandleAsync(new CreateEnvironmentRequest("Staging", null, 0));
        await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(
                    apps,
                    "Password",
                    "default",
                    [new SecretValueOverride(environment.Uid, "staging")]
                )
            );

        var response = await Handler.HandleAsync(
            new ExecuteTransformPreviewRequest("${secret:Password}", [])
            {
                ReplaceSecrets = true,
                EnvironmentUid = environment.Uid,
                FolderUid = apps,
            }
        );

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo("staging");
    }

    [Test]
    public async Task Preview_FailingStep_IsNotSuccessful()
    {
        var response = await Handler.HandleAsync(
            new ExecuteTransformPreviewRequest(
                "not json",
                [new PreviewStep("JSON", new Dictionary<string, string?> { ["Path"] = "a", ["Value"] = "b" })]
            )
        );

        await Assert.That(response.Success).IsFalse();
        await Assert.That(response.Output).IsNotEmpty();
    }
}
