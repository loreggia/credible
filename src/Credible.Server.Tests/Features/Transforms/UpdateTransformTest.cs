using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Transforms;
using static Credible.Server.Tests.Features.Transforms.TransformTestData;

namespace Credible.Server.Tests.Features.Transforms;

public class UpdateTransformTest : FeatureTest<UpdateTransform.Handler>
{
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
        // in any order: the step order isn't saved yet (#323)
        await Assert.That(updated.Steps.Select(s => s.Name!)).IsEquivalentTo(["kept", "added"]);

        var kept = updated.Steps.Single(s => s.Name == "kept");
        await Assert.That(kept.Uid).IsEqualTo(keep.Uid);
        await Assert.That(kept.Options!["Expression"]).IsEqualTo("x");
        await Assert.That(kept.Options.ContainsKey("Value")).IsFalse();
    }

    [Test]
    public async Task Update_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new UpdateTransformRequest(Guid.NewGuid(), "Name", []))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(System.Net.HttpStatusCode.NotFound);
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
