using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Transforms;

public class CreateTransformTest : FeatureTest<CreateTransform.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task CreateTransform_SavesSteps()
    {
        var folderUid = await ServiceProvider.EnsureFolderAsync("Apps");
        var response = await Handler.HandleAsync(
            new CreateTransformRequest(
                folderUid,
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

    [Test]
    public async Task CreateTransform_NameTakenInTheFolder_IsRefused_ButNotInAnother()
    {
        var apps = await ServiceProvider.EnsureFolderAsync("Apps");
        var other = await ServiceProvider.EnsureFolderAsync("Other");
        await Handler.HandleAsync(new CreateTransformRequest(apps, "appsettings", []));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new CreateTransformRequest(apps, "AppSettings", []))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        await Handler.HandleAsync(new CreateTransformRequest(other, "appsettings", []));
        await Assert.That(await DbContext.Transforms.CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task CreateTransform_WithoutWriteOnTheFolder_IsForbidden()
    {
        var apps = await ServiceProvider.EnsureFolderAsync("Apps");

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new CreateTransformRequest(apps, "t", []))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Validation_NameWithSlash()
    {
        var apps = await ServiceProvider.EnsureFolderAsync("Apps");

        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateTransformRequest(apps, "a/b", []))
        );
    }
}
