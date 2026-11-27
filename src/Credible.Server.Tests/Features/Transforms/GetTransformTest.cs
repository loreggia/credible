using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using static Credible.Server.Tests.Features.Transforms.TransformTestData;

namespace Credible.Server.Tests.Features.Transforms;

public class GetTransformTest : FeatureTest<GetTransform.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task Get_ReturnsStepsWithOptions()
    {
        var created = await ServiceProvider.CreateTransformAsync("Transform", TextStep("step", "a", "b"));

        var response = await Handler.HandleAsync(new GetTransformRequest(created.Uid));

        await Assert.That(response.Uid).IsEqualTo(created.Uid);
        await Assert.That(response.Name).IsEqualTo("Transform");
        var step = response.Steps.Single();
        await Assert.That(step.Name).IsEqualTo("step");
        await Assert.That(step.Type).IsEqualTo("Text");
        await Assert.That(step.Options!["Expression"]).IsEqualTo("a");
        await Assert.That(step.Options["Value"]).IsEqualTo("b");
    }

    [Test]
    public async Task Get_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetTransformRequest(Guid.NewGuid()))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new GetTransformRequest(Guid.Empty)));
    }
}
