using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Primitives;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// The controller passes every uploaded file to the handlers, whatever its part is named.
/// </summary>
public class SecretsControllerTest : FeatureTest
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    [Test]
    public async Task Create_PassesTheFilesOfAllParts()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Folder");
        var controller = CreateController(Utils.CreateFiles((SecretFileParts.Default, "cert.pem", "content")));

        var response = await controller.CreateAsync(
            new CreateSecretRequest(folder.Uid, "Cert", null, null, SecretKind.File),
            ServiceProvider.GetRequiredService<CreateSecret.Handler>(),
            CancellationToken.None
        );

        var value = await DbContext.SecretValues.SingleAsync(v => v.Secret.Uid == response.Uid);
        await Assert.That(value.FileName).IsEqualTo("cert.pem");
    }

    private static SecretsController CreateController(IFormFileCollection files)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.ContentType = "multipart/form-data; boundary=test";
        httpContext.Features.Set<IFormFeature>(
            new FormFeature(new FormCollection(new Dictionary<string, StringValues>(), files))
        );

        return new SecretsController { ControllerContext = new ControllerContext { HttpContext = httpContext } };
    }
}
