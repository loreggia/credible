using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;
using static Credible.Server.Tests.Features.Transforms.TransformTestData;

namespace Credible.Server.Tests.Features.Transforms;

public class UpdateTransformTest : FeatureTest<UpdateTransform.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Transforms, PermissionLevel.Write), new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task Update_RenamesAndUpdatesAddsAndRemovesSteps()
    {
        var created = await ServiceProvider.CreateTransformAsync(
            "Old",
            TextStep("keep", "a", "b"),
            TextStep("remove", "c", "d")
        );
        var getHandler = ServiceProvider.GetRequiredService<GetTransform.Handler>();
        var steps = (await getHandler.HandleAsync(new GetTransformRequest(created.Uid))).Steps;
        var keep = steps.Single(s => s.Name == "keep");

        var response = await Handler.HandleAsync(
            new UpdateTransformRequest(
                created.Uid,
                "New",
                [
                    new UpdateTransformRequest.TransformStep(
                        keep.Uid,
                        "kept",
                        "Text",
                        new Dictionary<string, string?> { ["Expression"] = "x" }
                    ),
                    new UpdateTransformRequest.TransformStep(null, "added", "JSON", null),
                ]
            )
        );

        await Assert.That(response.Name).IsEqualTo("New");

        var updated = await getHandler.HandleAsync(new GetTransformRequest(created.Uid));
        await Assert.That(updated.Name).IsEqualTo("New");
        await Assert
            .That(updated.Steps.Select(s => s.Name!))
            .IsEquivalentTo(["kept", "added"], CollectionOrdering.Matching);

        var kept = updated.Steps.Single(s => s.Name == "kept");
        await Assert.That(kept.Uid).IsEqualTo(keep.Uid);
        await Assert.That(kept.Options!["Expression"]).IsEqualTo("x");
        await Assert.That(kept.Options.ContainsKey("Value")).IsFalse();
    }

    [Test]
    public async Task Update_SavesTheOrderOfTheRequest()
    {
        var created = await ServiceProvider.CreateTransformAsync(
            "t",
            TextStep("a", "a", "a"),
            TextStep("b", "b", "b"),
            TextStep("c", "c", "c")
        );
        var getHandler = ServiceProvider.GetRequiredService<GetTransform.Handler>();
        var steps = (await getHandler.HandleAsync(new GetTransformRequest(created.Uid))).Steps.ToDictionary(s =>
            s.Name!
        );

        // moved, and a new step in the middle
        await Handler.HandleAsync(
            new UpdateTransformRequest(
                created.Uid,
                "t",
                [Existing(steps["c"]), Existing(steps["a"]), new(null, "new", "Text", null), Existing(steps["b"])]
            )
        );

        var updated = await getHandler.HandleAsync(new GetTransformRequest(created.Uid));
        await Assert
            .That(updated.Steps.Select(s => s.Name!))
            .IsEquivalentTo(["c", "a", "new", "b"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task StepsSavedWithoutOrder_KeepTheirCreationOrder()
    {
        var created = await ServiceProvider.CreateTransformAsync(
            "t",
            TextStep("first", "a", "a"),
            TextStep("second", "b", "b"),
            TextStep("third", "c", "c")
        );
        // like steps saved before the order was: all 0
        await DbContext.Set<TransformStepEntity>().ExecuteUpdateAsync(s => s.SetProperty(x => x.Order, 0));

        var steps = (
            await ServiceProvider
                .GetRequiredService<GetTransform.Handler>()
                .HandleAsync(new GetTransformRequest(created.Uid))
        ).Steps;

        await Assert
            .That(steps.Select(s => s.Name!))
            .IsEquivalentTo(["first", "second", "third"], CollectionOrdering.Matching);
    }

    private static UpdateTransformRequest.TransformStep Existing(GetTransformResponse.TransformStep step) =>
        new(step.Uid, step.Name!, step.Type, step.Options?.ToDictionary());

    [Test]
    public async Task Update_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateTransformRequest(Guid.NewGuid(), "Name", []))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateTransformRequest(Guid.Empty, "Name", []))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new UpdateTransformRequest(Guid.NewGuid(), "", []))
        );
    }
}
