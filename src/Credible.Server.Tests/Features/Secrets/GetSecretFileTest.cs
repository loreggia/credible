using Credible.Server.Features.Environments;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class GetSecretFileTest : FeatureTest<GetSecretFile.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    [Test]
    public async Task GetFile_ReturnsTheDefaultFile()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret", withFile: true);

        var response = await Handler.HandleAsync(new GetSecretFileRequest(uid));

        await Assert.That(response.Name).IsEqualTo("test.txt");
        await Assert.That(response.ContentType).IsEqualTo("text/plain");
        await Assert.That(await new StreamReader(response.Stream).ReadToEndAsync()).IsEqualTo("Test");
    }

    [Test]
    public async Task GetFile_ResolvesTheEnvironmentsFile_ThenTheDefault()
    {
        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        var production = await createEnvironment.HandleAsync(new CreateEnvironmentRequest("production", null, 0));
        await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null, 0));
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var created = await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(
                    folder.Uid,
                    "Cert",
                    null,
                    [new SecretValueOverride(production.Uid, null)],
                    SecretKind.File
                )
                {
                    Files = Utils.CreateFiles(
                        (SecretFileParts.Default, "default.pem", "default"),
                        (SecretFileParts.ForEnvironment(production.Uid), "prod.pem", "prod")
                    ),
                }
            );

        var prod = await Handler.HandleAsync(new GetSecretFileRequest(created.Uid, "production"));
        var staging = await Handler.HandleAsync(new GetSecretFileRequest(created.Uid, "staging"));

        await Assert.That(prod.Name).IsEqualTo("prod.pem");
        await Assert.That(await new StreamReader(prod.Stream).ReadToEndAsync()).IsEqualTo("prod");
        await Assert.That(staging.Name).IsEqualTo("default.pem");
    }

    [Test]
    public async Task GetFile_OfAValueSecret_IsBadRequest()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret");

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretFileRequest(uid))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task GetFile_WithoutPermission_IsForbidden()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var uid = await ServiceProvider.CreateSecretAsync(folder.Uid, "Secret", withFile: true);

        UseNormalUser(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretFileRequest(uid))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task GetFile_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretFileRequest(Guid.NewGuid()))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }
}
