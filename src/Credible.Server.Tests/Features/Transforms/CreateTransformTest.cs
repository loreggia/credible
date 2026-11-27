using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Transforms;

public class CreateTransformTest : FeatureTest<CreateTransform.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task CreateTransform_SavesSteps()
    {
        var response = await Handler.HandleAsync(
            new CreateTransformRequest(
                "t",
                [
                    new CreateTransformRequest.TransformStep(
                        "step",
                        "Text",
                        new Dictionary<string, string?> { ["Expression"] = "a" }
                    ),
                ]
            )
        );

        var entity = await DbContext.Transforms.Include(t => t.Steps).SingleAsync(t => t.Uid == response.Uid);

        await Assert.That(entity.Steps).Count().IsEqualTo(1);
        await Assert.That(entity.Steps[0].Name).IsEqualTo("step");
        await Assert
            .That(Server.Features.Transforms.Shared.DeserializeOptions(entity.Steps[0].Options)!["Expression"])
            .IsEqualTo("a");
    }
}
