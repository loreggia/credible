using System.Globalization;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Tests.Features.Secrets;

public class GetSecretValueTest : FeatureTest<GetSecretValue.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task GetSecretValue_ByPath_IgnoresCase()
    {
        await CreateSecretsAsync();

        var response = await Handler.HandleAsync(new GetSecretValueRequest("parent/CHILD/MY-SECRET"));

        await Assert.That(response.Name).IsEqualTo("My-Secret");
        await Assert.That(response.Value).IsEqualTo("Value");
    }

    [Test]
    public async Task GetSecretValue_ByPath_IgnoresCaseInEveryLanguage()
    {
        await CreateSecretsAsync("Mail-Id");
        // where the lower case of I is a dotless i
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

        var response = await Handler.HandleAsync(new GetSecretValueRequest("Parent/Child/MAIL-ID"));

        await Assert.That(response.Name).IsEqualTo("Mail-Id");
    }

    [Test]
    public async Task GetSecretValue_PartialName_IsNotFound()
    {
        await CreateSecretsAsync();

        await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretValueRequest("Parent/Child/secret"))
        );
    }

    [Test]
    public async Task GetSecretValue_MissingFolder_IsNotFound()
    {
        await CreateSecretsAsync();

        await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new GetSecretValueRequest("Parent/Other/My-Secret"))
        );
    }

    private async Task CreateSecretsAsync(string name = "My-Secret")
    {
        var createFolderHandler = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        var parent = await createFolderHandler.HandleAsync(new CreateFolderRequest("Parent", null, null));
        var child = await createFolderHandler.HandleAsync(new CreateFolderRequest("Child", parent.Uid, null));

        var createSecretHandler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        await createSecretHandler.HandleAsync(new CreateSecretRequest(child.Uid, name, "Value"));
    }
}
