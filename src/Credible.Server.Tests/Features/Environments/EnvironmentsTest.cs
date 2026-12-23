using Credible.Server.Features.Environments;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Environments;

public class EnvironmentsTest : FeatureTest
{
    protected override bool UseAuditInterceptor => true;

    private CreateEnvironment.Handler Create => ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();

    private DeleteEnvironment.Handler Delete => ServiceProvider.GetRequiredService<DeleteEnvironment.Handler>();

    private EnvironmentList.Handler List => ServiceProvider.GetRequiredService<EnvironmentList.Handler>();

    private MoveEnvironment.Handler Move => ServiceProvider.GetRequiredService<MoveEnvironment.Handler>();

    private UpdateEnvironment.Handler Update => ServiceProvider.GetRequiredService<UpdateEnvironment.Handler>();

    [Test]
    public async Task Create_Update_Delete()
    {
        await GrantAreaAsync(PermissionArea.Environments, PermissionLevel.Write);

        var created = await Create.HandleAsync(new CreateEnvironmentRequest("staging", "Pre-production"));

        var entity = await DbContext.Environments.AsNoTracking().SingleAsync(e => e.Uid == created.Uid);
        await Assert.That(entity.Name).IsEqualTo("staging");
        await Assert.That(entity.NormalizedName).IsEqualTo("STAGING");
        await Assert.That(entity.Description).IsEqualTo("Pre-production");

        await Update.HandleAsync(new UpdateEnvironmentRequest(created.Uid, "Staging", null));

        entity = await DbContext.Environments.AsNoTracking().SingleAsync(e => e.Uid == created.Uid);
        await Assert.That(entity.Name).IsEqualTo("Staging");
        await Assert.That(entity.Description).IsNull();

        await Delete.HandleAsync(new DeleteEnvironmentRequest(created.Uid));

        await Assert.That(await DbContext.Environments.AnyAsync()).IsFalse();
    }

    [Test]
    public async Task List_IsInTheOrderOfCreation_AndFiltered()
    {
        await CreateAsync("staging", "Development", "dev-local", "production");

        await AssertOrderAsync("staging", "Development", "dev-local", "production");

        var filtered = await List.HandleAsync(new EnvironmentListRequest { Filter = "DEV" });

        await Assert.That(filtered.TotalCount).IsEqualTo(2);
    }

    [Test]
    [Arguments("b", -1, "b,a,c,d")]
    [Arguments("b", 1, "a,c,b,d")]
    [Arguments("a", 2, "b,c,a,d")]
    // stops at the ends
    [Arguments("a", -1, "a,b,c,d")]
    [Arguments("d", 1, "a,b,c,d")]
    [Arguments("c", int.MinValue, "c,a,b,d")]
    [Arguments("b", int.MaxValue, "a,c,d,b")]
    public async Task Move_ByAnOffset(string name, int offset, string expected)
    {
        await CreateAsync("a", "b", "c", "d");

        await MoveAsync(name, offset);

        await AssertOrderAsync(expected.Split(','));
    }

    [Test]
    public async Task Move_AfterADeletion_AndWithEqualSortOrders()
    {
        await CreateAsync("a", "b", "c", "d");
        await Delete.HandleAsync(new DeleteEnvironmentRequest(await GetUidAsync("b")));

        await MoveAsync("d", -1);
        await AssertOrderAsync("a", "d", "c");

        // e.g. from before environments had an order of their own: they were sorted by name
        await DbContext.Environments.ExecuteUpdateAsync(e => e.SetProperty(x => x.SortOrder, 0));
        DbContext.ChangeTracker.Clear();
        await AssertOrderAsync("a", "c", "d");

        await MoveAsync("a", 1);
        await AssertOrderAsync("c", "a", "d");

        await CreateAsync("b");
        await AssertOrderAsync("c", "a", "d", "b");
    }

    [Test]
    public async Task Move_RecordsOnlyTheEnvironmentsThatChangedPlaces()
    {
        await CreateAsync("a", "b", "c", "d");
        await DbContext.Audit.ExecuteDeleteAsync();

        await MoveAsync("c", -1);

        await Assert.That(await DbContext.Audit.CountAsync()).IsEqualTo(2);
    }

    [Test]
    public async Task Move_Refused()
    {
        await CreateAsync("a");
        var uid = await GetUidAsync("a");

        await Assert.ThrowsAsync<ValidationException>(() => Move.HandleAsync(new MoveEnvironmentRequest(uid, 0)));
        await Assert
            .ThrowsAsync<ApiException>(() => Move.HandleAsync(new MoveEnvironmentRequest(Guid.NewGuid(), 1)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);

        UseNormalUser();
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);
        await Assert
            .ThrowsAsync<ApiException>(() => Move.HandleAsync(new MoveEnvironmentRequest(uid, 1)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task List_NeedsOnlyAuthentication()
    {
        UseAdminUser();
        await Create.HandleAsync(new CreateEnvironmentRequest("staging", null));

        UseNormalUser();
        await Assert.That((await List.HandleAsync(new EnvironmentListRequest())).TotalCount).IsEqualTo(1);

        UseClient();
        await Assert.That((await List.HandleAsync(new EnvironmentListRequest())).TotalCount).IsEqualTo(1);
    }

    [Test]
    public async Task Changes_NeedWriteOnEnvironments()
    {
        UseAdminUser();
        var created = await Create.HandleAsync(new CreateEnvironmentRequest("staging", null));

        UseNormalUser();
        await GrantAreaAsync(PermissionArea.Folders, PermissionLevel.Write);

        await Assert
            .ThrowsAsync<ApiException>(() => Create.HandleAsync(new CreateEnvironmentRequest("production", null)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Update.HandleAsync(new UpdateEnvironmentRequest(created.Uid, "renamed", null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
        await Assert
            .ThrowsAsync<ApiException>(() => Delete.HandleAsync(new DeleteEnvironmentRequest(created.Uid)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);

        UseClient();

        await Assert
            .ThrowsAsync<ApiException>(() => Create.HandleAsync(new CreateEnvironmentRequest("production", null)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Names_AreUniqueIgnoringCase()
    {
        UseAdminUser();
        var staging = await Create.HandleAsync(new CreateEnvironmentRequest("staging", null));
        var production = await Create.HandleAsync(new CreateEnvironmentRequest("production", null));

        await Assert
            .ThrowsAsync<ApiException>(() => Create.HandleAsync(new CreateEnvironmentRequest("STAGING", null)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .ThrowsAsync<ApiException>(() =>
                Update.HandleAsync(new UpdateEnvironmentRequest(production.Uid, "Staging", null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.BadRequest);

        // an environment may change the case of its own name
        await Update.HandleAsync(new UpdateEnvironmentRequest(staging.Uid, "Staging", null));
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
            Create.HandleAsync(new CreateEnvironmentRequest(name, null))
        );
    }

    [Test]
    public async Task UpdateAndDelete_UnknownEnvironment_IsNotFound()
    {
        UseAdminUser();

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Update.HandleAsync(new UpdateEnvironmentRequest(Guid.NewGuid(), "staging", null))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .ThrowsAsync<ApiException>(() => Delete.HandleAsync(new DeleteEnvironmentRequest(Guid.NewGuid())))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    private async Task CreateAsync(params string[] names)
    {
        UseAdminUser();
        foreach (var name in names)
        {
            await Create.HandleAsync(new CreateEnvironmentRequest(name, null));
        }
    }

    private async Task MoveAsync(string name, int offset) =>
        await Move.HandleAsync(new MoveEnvironmentRequest(await GetUidAsync(name), offset));

    private async Task<Guid> GetUidAsync(string name) =>
        (await DbContext.Environments.AsNoTracking().SingleAsync(e => e.Name == name)).Uid;

    private async Task AssertOrderAsync(params string[] names)
    {
        var list = await List.HandleAsync(new EnvironmentListRequest());
        await Assert.That(list.Items.Select(e => e.Name)).IsEquivalentTo(names, CollectionOrdering.Matching);
    }
}
