using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Credible.Transforms.Extensions;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// Reading several values at once gives each secret its value or its error, like reading them one by one.
/// </summary>
public class GetSecretValuesTest : FeatureTest<GetSecretValues.Handler>
{
    private readonly Guid _clientUid = Guid.NewGuid();
    private Guid _apps;
    private Guid _other;
    private Guid _staging;

    protected override bool UseAdminByDefault => true;

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        _staging = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null, 1))).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        _apps = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;
        _other = (await createFolder.HandleAsync(new CreateFolderRequest("Other", null, null))).Uid;

        var createSecret = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        await createSecret.HandleAsync(
            new CreateSecretRequest(_apps, "Db", "default", [new SecretValueOverride(_staging, "stage")])
        );
        await createSecret.HandleAsync(new CreateSecretRequest(_apps, "ApiKey", "key"));
        await createSecret.HandleAsync(new CreateSecretRequest(_other, "Token", "token"));
        await ServiceProvider.CreateSecretAsync(_apps, "Cert", withFile: true);
    }

    [Test]
    public async Task Values_InTheRequestedOrder_WithTheEnvironmentsFallback()
    {
        var response = await Handler.HandleAsync(
            new GetSecretValuesRequest([new("Apps/ApiKey"), new("apps/DB")], "staging")
        );

        await Assert.That(response.Items.Select(i => i.Path)).IsEquivalentTo(["Apps/ApiKey", "apps/DB"]);
        // ApiKey has no override for staging: its default value
        await Assert.That(response.Items[0].Value).IsEqualTo("key");
        await Assert.That(response.Items[1].Value).IsEqualTo("stage");
        await Assert.That(response.Items.All(i => i.Error == null && i.Uid != null)).IsTrue();
    }

    [Test]
    public async Task MissingSecretsAndFolders_AreNotFound_TheOthersAreRead()
    {
        var response = await Handler.HandleAsync(
            new GetSecretValuesRequest([new("Apps/Missing"), new("Nowhere/Db"), new("Apps/Db")])
        );

        await Assert.That(response.Items[0].Error).IsEqualTo(SecretValueError.NotFound);
        await Assert.That(response.Items[0].Message).IsEqualTo("The secret Apps/Missing does not exist.");
        await Assert.That(response.Items[0].Value).IsNull();
        await Assert.That(response.Items[1].Error).IsEqualTo(SecretValueError.NotFound);
        await Assert.That(response.Items[2].Value).IsEqualTo("default");
    }

    [Test]
    public async Task Client_GetsOnlyWhatItMayRead()
    {
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    _apps,
                    [new PermissionUpdateItem(null, _clientUid, PermissionType.Client, PermissionLevel.Read, [])]
                )
            );
        UseClient(_clientUid);

        var response = await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/Db"), new("Other/Token")]));

        await Assert.That(response.Items[0].Value).IsEqualTo("default");
        await Assert.That(response.Items[1].Error).IsNotNull().And.IsNotEqualTo(SecretValueError.Gone);
        await Assert.That(response.Items[1].Value).IsNull();
    }

    [Test]
    public async Task RevokedValue_IsGone()
    {
        var uid = (await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/Db")]))).Items[0].Uid!.Value;
        await ServiceProvider
            .GetRequiredService<RevokeSecretValue.Handler>()
            .HandleAsync(new RevokeSecretValueRequest(uid, null, "leaked"));

        var response = await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/Db"), new("Apps/ApiKey")]));

        await Assert.That(response.Items[0].Error).IsEqualTo(SecretValueError.Gone);
        await Assert.That(response.Items[0].Message).IsEqualTo("Apps/Db is revoked.");
        await Assert.That(response.Items[1].Value).IsEqualTo("key");
    }

    [Test]
    public async Task ExpiredValue_IsServed_WithItsExpiry()
    {
        var uid = (await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/ApiKey")]))).Items[0].Uid!.Value;
        await ServiceProvider
            .GetRequiredService<UpdateSecret.Handler>()
            .HandleAsync(
                new UpdateSecretRequest(uid, "ApiKey", "key") { ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1) }
            );

        var item = (await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/ApiKey")]))).Items[0];

        await Assert.That(item.Value).IsEqualTo("key");
        await Assert.That(item.Expiry!.IsExpired).IsTrue();
    }

    [Test]
    public async Task FileSecret_HasItsKind_AndNoValue()
    {
        var item = (await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/Cert")]))).Items[0];

        await Assert.That(item.Error).IsNull();
        await Assert.That(item.Kind).IsEqualTo(SecretKind.File);
        await Assert.That(item.Value).IsNull();
    }

    [Test]
    public async Task Versions_AreRead_AndAnInvalidOneIsAnError()
    {
        var uid = (await Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/ApiKey")]))).Items[0].Uid!.Value;
        await ServiceProvider
            .GetRequiredService<UpdateSecret.Handler>()
            .HandleAsync(new UpdateSecretRequest(uid, "ApiKey", "new key"));

        var response = await Handler.HandleAsync(
            new GetSecretValuesRequest([new("Apps/ApiKey", 1), new("Apps/ApiKey"), new("Apps/ApiKey", 0)])
        );

        await Assert.That(response.Items[0].Value).IsEqualTo("key");
        await Assert.That(response.Items[1].Value).IsEqualTo("new key");
        await Assert.That(response.Items[1].Version).IsEqualTo(2);
        await Assert.That(response.Items[2].Error).IsEqualTo(SecretValueError.Invalid);
    }

    [Test]
    public async Task Request_IsValidated()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new GetSecretValuesRequest([])));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new GetSecretValuesRequest([new("")])));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new GetSecretValuesRequest([new("Apps/Db")], "not valid!"))
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(
                new GetSecretValuesRequest(
                    Enumerable
                        .Range(0, GetSecretValuesRequest.MaxSecrets + 1)
                        .Select(i => new SecretValueReference($"Apps/{i}"))
                        .ToList()
                )
            )
        );
    }
}
