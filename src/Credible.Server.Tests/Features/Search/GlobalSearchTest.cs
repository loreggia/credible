using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Search;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Search;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Search;

/// <summary>
/// The global search over folders, secrets, transforms and the admin areas, with its operators.
/// </summary>
public class GlobalSearchTest : FeatureTest<GlobalSearch.Handler>
{
    private Guid _apps;
    private Guid _archive;
    private Guid _production;
    private Guid _web;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        _production = (
            await ServiceProvider
                .GetRequiredService<CreateEnvironment.Handler>()
                .HandleAsync(new CreateEnvironmentRequest("production", null, 1))
        ).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        _apps = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;
        _web = (await createFolder.HandleAsync(new CreateFolderRequest("Web", _apps, null))).Uid;
        _archive = (await createFolder.HandleAsync(new CreateFolderRequest("Archive", null, null))).Uid;
    }

    private async Task<Guid> CreateSecretAsync(
        Guid folderUid,
        string name,
        string value = "hunter2",
        DateTimeOffset? expiresAt = null,
        SecretValueOverride? @override = null
    )
    {
        var request = new CreateSecretRequest(folderUid, name, value, @override == null ? [] : [@override])
        {
            ExpiresAt = expiresAt,
        };
        return (await ServiceProvider.GetRequiredService<CreateSecret.Handler>().HandleAsync(request)).Uid;
    }

    private async Task CreateTransformAsync(Guid folderUid, string name)
    {
        await ServiceProvider
            .GetRequiredService<CreateTransform.Handler>()
            .HandleAsync(
                new CreateTransformRequest(
                    folderUid,
                    name,
                    [
                        new CreateTransformRequest.TransformStep(
                            "text",
                            TransformsGlobals.HandlerNames.Text,
                            new Dictionary<string, string?> { ["Expression"] = "unused", ["Value"] = "x" }
                        ),
                    ]
                )
            );
    }

    private async Task<SearchResponse> SearchAsync(string q, int? take = null) =>
        await Handler.HandleAsync(new SearchRequest(q) { Take = take });

    private async Task<List<string>> PathsAsync(string q, SearchResultType type = SearchResultType.Secret) =>
        (await SearchAsync(q)).Groups.SingleOrDefault(g => g.Type == type)?.Items.Select(i => i.Path ?? i.Name).ToList()
        ?? [];

    private async Task GrantFolderAsync(Guid folderUid, Guid userUid)
    {
        var folder = await DbContext.Folders.SingleAsync(f => f.Uid == folderUid);
        DbContext.Permissions.Add(
            new PermissionEntity
            {
                Folder = folder,
                ObjectUid = userUid,
                Type = PermissionType.User,
                Level = PermissionLevel.Read,
            }
        );
        await DbContext.SaveChangesAsync();
        await ServiceProvider.GetRequiredService<IPermissionService>().RefreshCacheAsync();
    }

    [Test]
    public async Task Words_MatchNamesAndFolderPaths_RankingNamesFirst()
    {
        await CreateSecretAsync(_archive, "Password");
        await CreateSecretAsync(_web, "DbPassword");
        await CreateSecretAsync(_apps, "Token");

        await Assert.That(await PathsAsync("pass")).IsEquivalentTo(["Archive/Password", "Apps/Web/DbPassword"]);
        // the prefix match first, then the name that contains it
        await Assert.That((await PathsAsync("pass"))[0]).IsEqualTo("Archive/Password");

        // by the folder's path, the folder itself too
        var web = await SearchAsync("web");
        await Assert
            .That(web.Groups.Single(g => g.Type == SearchResultType.Folder).Items.Single().Path)
            .IsEqualTo("Apps/Web");
        await Assert.That(await PathsAsync("web")).IsEquivalentTo(["Apps/Web/DbPassword"]);

        // every word has to match, also across the folder and the name
        await Assert.That(await PathsAsync("apps db")).IsEquivalentTo(["Apps/Web/DbPassword"]);
        await Assert.That(await PathsAsync("web/dbpass")).IsEquivalentTo(["Apps/Web/DbPassword"]);
    }

    [Test]
    public async Task Search_NeverMatchesValues()
    {
        await CreateSecretAsync(_apps, "Db", value: "hunter2");

        var response = await SearchAsync("hunter2");

        await Assert.That(response.Groups).IsEmpty();
    }

    [Test]
    public async Task Results_LinkToTheItemInItsFolder()
    {
        var uid = await CreateSecretAsync(_web, "Db");

        var result = (await SearchAsync("db")).Groups.Single().Items.Single();

        await Assert.That(result.Type).IsEqualTo(SearchResultType.Secret);
        await Assert.That(result.Id).IsEqualTo(uid.ToString());
        await Assert.That(result.Kind).IsEqualTo(SecretKind.Value);
        await Assert.That(result.Route).IsEqualTo($"/secrets?folder={_web}&item={uid}&type=Value");
    }

    [Test]
    public async Task Take_LimitsEachGroup_AndTheTotalCountsAll()
    {
        for (var i = 0; i < 4; i++)
        {
            await CreateSecretAsync(_apps, $"Key{i}");
        }

        var group = (await SearchAsync("key", take: 2)).Groups.Single();

        await Assert.That(group.TotalCount).IsEqualTo(4);
        await Assert.That(group.Items.Count).IsEqualTo(2);
    }

    [Test]
    public async Task OtherUsers_OnlyFindWhatTheyMayRead()
    {
        await CreateSecretAsync(_apps, "Db");
        await CreateSecretAsync(_archive, "OldDb");
        await CreateTransformAsync(_apps, "db-config");

        var other = Guid.NewGuid();
        UseNormalUser(other);
        await Assert.That((await SearchAsync("db")).Groups).IsEmpty();

        UseAdminUser();
        await GrantFolderAsync(_archive, other);
        UseNormalUser(other);

        var response = await SearchAsync("db");
        await Assert.That(response.Groups.Select(g => g.Type)).IsEquivalentTo([SearchResultType.Secret]);
        await Assert.That(response.Groups.Single().Items.Single().Path).IsEqualTo("Archive/OldDb");
    }

    [Test]
    public async Task AdminAreas_NeedTheirReadPermission()
    {
        await EnsureUserAsync();
        await GrantAreaAsync(PermissionArea.UserGroups, PermissionLevel.Read);
        DbContext.UserGroups.Add(new UserGroupEntity { Name = "Developers" });
        await DbContext.SaveChangesAsync();

        var response = await SearchAsync("dev");

        await Assert.That(response.Groups.Select(g => g.Type)).IsEquivalentTo([SearchResultType.UserGroup]);
        await Assert.That(response.Groups.Single().Items.Single().Route).IsEqualTo("/usergroups?search=Developers");

        UseNormalUser(Guid.NewGuid());
        await Assert.That((await SearchAsync("dev")).Groups).IsEmpty();
    }

    [Test]
    public async Task ServersOwnClients_AreNotFound()
    {
        await EnsureUserAsync();
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Read);
        var applications = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        foreach (
            var (clientId, name) in new[]
            {
                (SharedGlobals.UiClientId, "Credible UI"),
                (SharedGlobals.CliClientId, "Credible CLI"),
                ("pipeline", "Credible pipeline"),
            }
        )
        {
            await applications.CreateAsync(
                new OpenIddictApplicationDescriptor { ClientId = clientId, DisplayName = name }
            );
        }

        await Assert.That(await PathsAsync("credible", SearchResultType.Client)).IsEquivalentTo(["Credible pipeline"]);
    }

    [Test]
    public async Task Clients_UseNoAreas_AndFindTheirFolders()
    {
        var client = Guid.NewGuid();
        await CreateSecretAsync(_apps, "Db");
        await GrantFolderAsync(_apps, client);
        UseClient(client);

        await Assert.That(await PathsAsync("db")).IsEquivalentTo(["Apps/Db"]);
    }

    [Test]
    public async Task In_FindsItemsInTheFolderAndItsSubfolders()
    {
        await CreateSecretAsync(_apps, "Db");
        await CreateSecretAsync(_web, "Db");
        await CreateSecretAsync(_archive, "Db");

        await Assert.That(await PathsAsync("db in:Apps")).IsEquivalentTo(["Apps/Db", "Apps/Web/Db"]);
        await Assert.That(await PathsAsync("db in:apps/web/")).IsEquivalentTo(["Apps/Web/Db"]);
        await Assert.That(await PathsAsync("db -in:Apps")).IsEquivalentTo(["Archive/Db"]);
        // several are any of them
        await Assert.That(await PathsAsync("db in:Apps/Web in:Archive")).IsEquivalentTo(["Apps/Web/Db", "Archive/Db"]);
        await Assert.That(await PathsAsync("db in:Nothing")).IsEmpty();

        // the folders inside it, not the folder itself
        await Assert.That(await PathsAsync("in:Apps", SearchResultType.Folder)).IsEquivalentTo(["Apps/Web"]);
    }

    [Test]
    public async Task Type_ChoosesTheGroups()
    {
        await CreateSecretAsync(_apps, "Db");
        await CreateTransformAsync(_apps, "db-config");
        await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(_apps, "DbCert", null, null, SecretKind.File)
                {
                    Files = Utils.CreateFiles((SecretFileParts.Default, "cert.pem", "-----BEGIN")),
                }
            );

        async Task<List<string>> All(string q) =>
            (await SearchAsync(q)).Groups.SelectMany(g => g.Items).Select(i => i.Path ?? i.Name).ToList();

        await Assert.That(await All("db type:transform")).IsEquivalentTo(["Apps/db-config"]);
        await Assert.That(await All("db type:file")).IsEquivalentTo(["Apps/DbCert"]);
        await Assert.That(await All("db type:value")).IsEquivalentTo(["Apps/Db"]);
        await Assert.That(await All("db type:secret")).IsEquivalentTo(["Apps/Db", "Apps/DbCert"]);
        await Assert.That(await All("db type:value type:transform")).IsEquivalentTo(["Apps/Db", "Apps/db-config"]);
        await Assert.That(await All("db -type:secret")).IsEquivalentTo(["Apps/db-config"]);
        await Assert.That(await All("db -type:file")).IsEquivalentTo(["Apps/Db", "Apps/db-config"]);
        await Assert.That(await All("apps type:folder")).IsEquivalentTo(["Apps", "Apps/Web"]);
    }

    [Test]
    public async Task Is_FiltersByTheValuesStatus()
    {
        await CreateSecretAsync(_apps, "Active");
        await CreateSecretAsync(_apps, "Far", expiresAt: DateTimeOffset.UtcNow.AddDays(100));
        await CreateSecretAsync(_apps, "Soon", expiresAt: DateTimeOffset.UtcNow.AddDays(3));
        await CreateSecretAsync(_apps, "Gone", expiresAt: DateTimeOffset.UtcNow.AddDays(-1));
        var revoked = await CreateSecretAsync(_apps, "Revoked", expiresAt: DateTimeOffset.UtcNow.AddDays(-1));
        await ServiceProvider
            .GetRequiredService<RevokeSecretValue.Handler>()
            .HandleAsync(new RevokeSecretValueRequest(revoked));

        await Assert.That(await PathsAsync("is:expired")).IsEquivalentTo(["Apps/Gone"]);
        // like the folder's filter, expired values count as expiring soon too; revoked ones don't
        await Assert.That(await PathsAsync("is:expiring")).IsEquivalentTo(["Apps/Soon", "Apps/Gone"]);
        await Assert.That(await PathsAsync("is:revoked")).IsEquivalentTo(["Apps/Revoked"]);
        await Assert.That(await PathsAsync("is:active")).IsEquivalentTo(["Apps/Active", "Apps/Far", "Apps/Soon"]);
        await Assert
            .That(await PathsAsync("apps -is:revoked -is:expired"))
            .IsEquivalentTo(["Apps/Active", "Apps/Far", "Apps/Soon"]);

        // the status operators don't apply to folders and transforms
        await Assert
            .That((await SearchAsync("is:expired")).Groups.Select(g => g.Type))
            .IsEquivalentTo([SearchResultType.Secret]);

        var soon = (await SearchAsync("soon")).Groups.Single().Items.Single();
        await Assert.That(soon.Expiry!.IsExpiring).IsTrue();
        var gone = (await SearchAsync("revoked")).Groups.Single().Items.Single();
        await Assert.That(gone.IsRevoked).IsTrue();
    }

    [Test]
    public async Task Expires_ComparesTheExpiry()
    {
        await CreateSecretAsync(_apps, "Never");
        await CreateSecretAsync(_apps, "Soon", expiresAt: DateTimeOffset.UtcNow.AddDays(3));
        await CreateSecretAsync(_apps, "Later", expiresAt: DateTimeOffset.UtcNow.AddDays(40));

        await Assert.That(await PathsAsync("expires:<7d")).IsEquivalentTo(["Apps/Soon"]);
        await Assert.That(await PathsAsync("expires:<1w")).IsEquivalentTo(["Apps/Soon"]);
        await Assert.That(await PathsAsync("expires:>30d")).IsEquivalentTo(["Apps/Later"]);
        var date = DateTimeOffset.UtcNow.AddDays(10).ToString("yyyy-MM-dd");
        await Assert.That(await PathsAsync($"expires:<{date}")).IsEquivalentTo(["Apps/Soon"]);
        await Assert.That(await PathsAsync($"apps -expires:<{date}")).IsEquivalentTo(["Apps/Never", "Apps/Later"]);
    }

    [Test]
    public async Task Env_FindsOverrides_AndTheStatusOfThem()
    {
        await CreateSecretAsync(_apps, "Plain", expiresAt: DateTimeOffset.UtcNow.AddDays(-1));
        await CreateSecretAsync(
            _apps,
            "Overridden",
            @override: new SecretValueOverride(_production, "prod", DateTimeOffset.UtcNow.AddDays(2))
        );

        await Assert.That(await PathsAsync("env:production")).IsEquivalentTo(["Apps/Overridden"]);
        await Assert.That(await PathsAsync("env:Production is:expiring")).IsEquivalentTo(["Apps/Overridden"]);
        // the default value of Plain has expired, but it has no production override
        await Assert.That(await PathsAsync("env:production is:expired")).IsEmpty();
        await Assert.That(await PathsAsync("apps -env:production")).IsEquivalentTo(["Apps/Plain"]);
        await Assert.That(await PathsAsync("env:unknown")).IsEmpty();
    }

    [Test]
    public async Task UpdatedAndBy_LookAtTheChanges()
    {
        await CreateSecretAsync(_apps, "Db");
        await CreateTransformAsync(_apps, "db-config");
        var creator = (await DbContext.Secrets.SingleAsync()).Creator;

        await Assert.That(await PathsAsync("db updated:<1d")).IsEquivalentTo(["Apps/Db"]);
        await Assert.That(await PathsAsync("db updated:>1d")).IsEmpty();
        await Assert.That(await PathsAsync($"db by:\"{creator}\"")).IsEquivalentTo(["Apps/Db"]);
        await Assert.That(await PathsAsync("db by:somebody-else")).IsEmpty();
        await Assert.That(await PathsAsync("db by:somebody-else", SearchResultType.Transform)).IsEmpty();
        await Assert
            .That(await PathsAsync("db updated:<1d", SearchResultType.Transform))
            .IsEquivalentTo(["Apps/db-config"]);
    }

    [Test]
    public async Task OnlyOperators_SearchEverything()
    {
        await CreateSecretAsync(_apps, "Db");
        await CreateSecretAsync(_archive, "Old");

        await Assert.That(await PathsAsync("type:secret")).IsEquivalentTo(["Apps/Db", "Archive/Old"]);
    }

    [Test]
    public async Task EmptyQuery_FindsNothing()
    {
        await CreateSecretAsync(_apps, "Db");

        await Assert.That((await SearchAsync("  ")).Groups).IsEmpty();
    }

    [Test]
    [Arguments("color:red", "Unknown operator 'color:'")]
    [Arguments("is:pending", "Unknown value 'pending' of 'is:'")]
    [Arguments("expires:soon", "Invalid value 'soon' of 'expires:'")]
    [Arguments("in:\"Apps", "A quote isn't closed.")]
    public async Task InvalidQuery_IsABadRequest(string q, string message)
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() => SearchAsync(q));

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(exception.Message).StartsWith(message);
    }
}
