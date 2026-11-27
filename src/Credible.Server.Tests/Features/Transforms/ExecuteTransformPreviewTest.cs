using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.Extensions.Configuration;
using PreviewStep = Credible.Shared.Models.Transforms.ExecuteTransformPreviewRequest.TransformPreviewStep;

namespace Credible.Server.Tests.Features.Transforms;

public class ExecuteTransformPreviewTest : FeatureTest<ExecuteTransformPreview.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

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
    public async Task Preview_DoesNotResolveSecretPlaceholders()
    {
        var response = await Handler.HandleAsync(new ExecuteTransformPreviewRequest("${secret:Apps/Password}", []));

        await Assert.That(response.Output).IsEqualTo("${secret:Apps/Password}");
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
