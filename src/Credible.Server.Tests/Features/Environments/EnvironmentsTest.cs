using Credible.Server.Features.Environments;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Environments;

public class EnvironmentsTest : FeatureTest
{
    private CreateEnvironment.Handler Create => ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();

    private DeleteEnvironment.Handler Delete => ServiceProvider.GetRequiredService<DeleteEnvironment.Handler>();

    private EnvironmentList.Handler List => ServiceProvider.GetRequiredService<EnvironmentList.Handler>();

    private UpdateEnvironment.Handler Update => ServiceProvider.GetRequiredService<UpdateEnvironment.Handler>();

    [Test]
    public async Task Create_Update_Delete()
    {
        await GrantAreaAsync(PermissionArea.Environments, PermissionLevel.Write);

        var created = await Create.HandleAsync(new CreateEnvironmentRequest("staging", "Pre-production", 2));

        var entity = await DbContext.Environments.AsNoTracking().SingleAsync(e => e.Uid == created.Uid);
        await Assert.That(entity.Name).IsEqualTo("staging");
        await Assert.That(entity.NormalizedName).IsEqualTo("STAGING");
        await Assert.That(entity.Description).IsEqualTo("Pre-production");
        await Assert.That(entity.SortOrder).IsEqualTo(2);

        await Update.HandleAsync(new UpdateEnvironmentRequest(created.Uid, "Staging", null, 5));

        entity = await DbContext.Environments.AsNoTracking().SingleAsync(e => e.Uid == created.Uid);
        await Assert.That(entity.Name).IsEqualTo("Staging");
        await Assert.That(entity.Description).IsNull();
        await Assert.That(entity.SortOrder).IsEqualTo(5);

        await Delete.HandleAsync(new DeleteEnvironmentRequest(created.Uid));

        await Assert.That(await DbContext.Environments.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task List_IsSortedBySortOrderThenName_AndFiltered()
    {
        UseAdminUser();
        await Create.HandleAsync(new CreateEnvironmentRequest("production", null, 3));
        await Create.HandleAsync(new CreateEnvironmentRequest("staging", null, 2));
        await Create.HandleAsync(new CreateEnvironmentRequest("Development", null, 1));
        await Create.HandleAsync(new CreateEnvironmentRequest("dev-local", null, 1));

        var all = await List.HandleAsync(new EnvironmentListRequest());

        await Assert
            .That(all.Items.Select(e => e.Name))
            .IsEquivalentTo(["dev-local", "Development", "staging", "production"], CollectionOrdering.Matching);

        var filtered = await List.HandleAsync(new EnvironmentListRequest { Filter = "DEV" });

        await Assert.That(filtered.TotalCount).IsEqualTo(2);
    }

    [Test]
    public async Task List_NeedsOnlyAuthentication()
    {
        UseAdminUser();
        await Create.HandleAsync(new CreateEnvironmentRequest("staging", null, 0));

        UseNormalUser();
        await Assert.That((await List.HandleAsync(new EnvironmentListRequest())).TotalCount).IsEqualTo(1);

        UseClient();
        await Assert.That((await List.HandleAsync(new EnvironmentListRequest())).TotalCount).IsEqualTo(1);
    }

    [Test]
    public async Task Changes_NeedWriteOnEnvironments()
    {
        UseAdminUser();
        var created = await Create.HandleAsync(new CreateEnvironmentRequest("staging", null, 0));

        UseNormalUser();
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);

        await Assert
            .ThrowsAsync<ApiException>(() => Create.HandleAsync(new CreateEnvironmentRequest("production", null, 0)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Update.HandleAsync(new UpdateEnvironmentRequest(created.Uid, "renamed", null, 0))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => Delete.HandleAsync(new DeleteEnvironmentRequest(created.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);

        UseClient();

        await Assert
            .ThrowsAsync<ApiException>(() => Create.HandleAsync(new CreateEnvironmentRequest("production", null, 0)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Names_AreUniqueIgnoringCase()
    {
        UseAdminUser();
        var staging = await Create.HandleAsync(new CreateEnvironmentRequest("staging", null, 0));
        var production = await Create.HandleAsync(new CreateEnvironmentRequest("production", null, 0));

        await Assert
            .ThrowsAsync<ApiException>(() => Create.HandleAsync(new CreateEnvironmentRequest("STAGING", null, 0)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Update.HandleAsync(new UpdateEnvironmentRequest(production.Uid, "Staging", null, 0))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);

        // an environment may change the case of its own name
        await Update.HandleAsync(new UpdateEnvironmentRequest(staging.Uid, "Staging", null, 0));
    }

    [Test]
    [Arguments("")]
    [Arguments("prod/eu")]
    [Arguments("with space")]
    [Arguments("-leading-dash")]
    [Arguments("ümlaut")]
    public async Task InvalidNames_AreRejected(string name)
    {
        UseAdminUser();

        await Assert.ThrowsAsync<ValidationException>(() =>
            Create.HandleAsync(new CreateEnvironmentRequest(name, null, 0))
        );
    }

    [Test]
    public async Task UpdateAndDelete_UnknownEnvironment_IsNotFound()
    {
        UseAdminUser();

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Update.HandleAsync(new UpdateEnvironmentRequest(Guid.NewGuid(), "staging", null, 0))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .ThrowsAsync<ApiException>(() => Delete.HandleAsync(new DeleteEnvironmentRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }
}
