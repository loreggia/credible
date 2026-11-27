using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Microsoft.EntityFrameworkCore;
using static Credible.Server.Tests.Features.Transforms.TransformTestData;

namespace Credible.Server.Tests.Features.Transforms;

public class DeleteTransformTest : FeatureTest<DeleteTransform.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task Delete_RemovesTransformAndSteps()
    {
        var deleted = await ServiceProvider.CreateTransformAsync("Delete", TextStep("step", "a", "b"));
        var other = await ServiceProvider.CreateTransformAsync("Other", TextStep("step", "a", "b"));

        await Handler.HandleAsync(new DeleteTransformRequest(deleted.Uid));

        await Assert.That(await DbContext.Transforms.Select(t => t.Uid).ToListAsync()).IsEquivalentTo([other.Uid]);
        await Assert.That(await DbContext.Set<TransformStepEntity>().CountAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task Delete_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new DeleteTransformRequest(Guid.NewGuid()))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new DeleteTransformRequest(Guid.Empty))
        );
    }
}
