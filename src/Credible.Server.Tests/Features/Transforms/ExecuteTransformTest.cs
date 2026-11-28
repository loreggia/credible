using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Transforms;

public class ExecuteTransformTest : FeatureTest<ExecuteTransform.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    private const string Placeholder = "${secret:Apps/Web/Password}";

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
    }

    [Test]
    public async Task Execute_ByUid()
    {
        var created = await ServiceProvider.CreateTransformAsync("t", TextStep("a", "b"));

        var response = await Handler.HandleAsync(new ExecuteTransformRequest(created.Uid.ToString(), "aa"));

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo("bb");
    }

    [Test]
    public async Task Execute_RunsTheStepsInTheirSavedOrder()
    {
        // a -> b -> c, reordered to b -> c first: "a" only becomes "b"
        var created = await ServiceProvider.CreateTransformAsync(
            "t",
            TransformTestData.TextStep("a to b", "a", "b"),
            TransformTestData.TextStep("b to c", "b", "c")
        );
        await Assert.That((await Handler.HandleAsync(new ExecuteTransformRequest("t", "a"))).Output).IsEqualTo("c");

        var steps = (
            await ServiceProvider
                .GetRequiredService<GetTransform.Handler>()
                .HandleAsync(new GetTransformRequest(created.Uid))
        ).Steps;
        await ServiceProvider
            .GetRequiredService<UpdateTransform.Handler>()
            .HandleAsync(
                new UpdateTransformRequest(
                    created.Uid,
                    "t",
                    steps
                        .Reverse()
                        .Select(s => new UpdateTransformRequest.TransformStep(
                            s.Uid,
                            s.Name!,
                            s.Type,
                            s.Options?.ToDictionary()
                        ))
                )
            );

        await Assert.That((await Handler.HandleAsync(new ExecuteTransformRequest("t", "a"))).Output).IsEqualTo("b");
    }

    [Test]
    public async Task Execute_Missing_IsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new ExecuteTransformRequest("missing", "input"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Execute_ReplacesPlaceholdersInInput()
    {
        await CreateSecretAsync("p@ss");
        await CreateTransformAsync("t", TextStep("unused", "x"));

        var response = await Handler.HandleAsync(
            new ExecuteTransformRequest("t", $"pw={Placeholder};again={Placeholder}")
        );

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo("pw=p@ss;again=p@ss");
    }

    [Test]
    public async Task Execute_PlaceholderPath_IgnoresCaseAndSpaces()
    {
        await CreateSecretAsync("p@ss");
        await CreateTransformAsync("t", TextStep("unused", "x"));

        var response = await Handler.HandleAsync(new ExecuteTransformRequest("t", "${secret: apps/web/PASSWORD }"));

        await Assert.That(response.Output).IsEqualTo("p@ss");
    }

    [Test]
    public async Task Execute_ReplacesPlaceholdersInStepValues_EscapedByTheHandler()
    {
        await CreateSecretAsync("a\"b");
        await CreateTransformAsync(
            "t",
            new CreateTransformRequest.TransformStep(
                "json",
                TransformsGlobals.HandlerNames.Json,
                new Dictionary<string, string?>
                {
                    ["Path"] = "Password",
                    ["Value"] = Placeholder,
                    ["Indented"] = "false",
                }
            )
        );

        var response = await Handler.HandleAsync(new ExecuteTransformRequest("t", """{"Password":""}"""));

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo("""{"Password":"a\"b"}""");
    }

    [Test]
    public async Task Execute_KeepVariables_LeavesPlaceholders()
    {
        await CreateSecretAsync("p@ss");
        await CreateTransformAsync("t", TextStep("TOKEN", Placeholder));

        var response = await Handler.HandleAsync(
            new ExecuteTransformRequest("t", $"{Placeholder} TOKEN", KeepVariables: true)
        );

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo($"{Placeholder} {Placeholder}");
    }

    [Test]
    public async Task Execute_MissingSecret_Fails()
    {
        await CreateSecretAsync("p@ss");
        await CreateTransformAsync("t", TextStep("unused", "x"));

        var response = await Handler.HandleAsync(new ExecuteTransformRequest("t", "${secret:Apps/Web/Other}"));

        await Assert.That(response.Success).IsFalse();
        await Assert.That(response.Output).Contains("Apps/Web/Other");
    }

    [Test]
    public async Task Execute_ByPath_IgnoringCase()
    {
        var folderUid = await ServiceProvider.EnsureFolderAsync("Apps/Web");
        await ServiceProvider.CreateTransformAsync(folderUid, "appsettings", TextStep("a", "b"));

        var response = await Handler.HandleAsync(new ExecuteTransformRequest("apps/WEB/AppSettings", "aa"));

        await Assert.That(response.Output).IsEqualTo("bb");
    }

    [Test]
    public async Task Execute_NameInSeveralFolders_NeedsThePath()
    {
        await ServiceProvider.CreateTransformAsync(
            await ServiceProvider.EnsureFolderAsync("Apps"),
            "t",
            TextStep("a", "b")
        );
        await ServiceProvider.CreateTransformAsync(
            await ServiceProvider.EnsureFolderAsync("Other"),
            "t",
            TextStep("a", "c")
        );

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new ExecuteTransformRequest("t", "a"))
        );
        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);

        var response = await Handler.HandleAsync(new ExecuteTransformRequest("Other/t", "a"));
        await Assert.That(response.Output).IsEqualTo("c");
    }

    [Test]
    public async Task Execute_PlaceholderWithoutFolder_IsASecretInTheTransformsFolder()
    {
        await CreateSecretAsync("p@ss");
        var web = await ServiceProvider.EnsureFolderAsync("Apps/Web");
        await ServiceProvider.CreateTransformAsync(web, "t", TextStep("unused", "x"));

        var response = await Handler.HandleAsync(new ExecuteTransformRequest("Apps/Web/t", "${secret:Password}"));

        await Assert.That(response.Success).IsTrue();
        await Assert.That(response.Output).IsEqualTo("p@ss");
    }

    [Test]
    public async Task Execute_ClientWithoutReadOnTheFolder_IsForbidden()
    {
        await CreateTransformAsync("t", TextStep("a", "b"));

        UseClient(Guid.NewGuid());
        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            Handler.HandleAsync(new ExecuteTransformRequest("Transforms/t", "a"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Execute_ClientWithReadOnTheFolder_RunsIt()
    {
        await CreateTransformAsync("t", TextStep("a", "b"));
        var clientUid = Guid.NewGuid();
        await GrantClientReadAsync(clientUid, TransformTestData.FolderName);

        UseClient(clientUid);
        var response = await Handler.HandleAsync(new ExecuteTransformRequest("t", "a"));

        await Assert.That(response.Output).IsEqualTo("b");
    }

    [Test]
    public async Task Execute_SecretWithoutPermission_Fails()
    {
        await CreateSecretAsync("p@ss");
        await CreateTransformAsync("t", TextStep("TOKEN", Placeholder));
        var clientUid = Guid.NewGuid();
        await GrantClientReadAsync(clientUid, TransformTestData.FolderName);

        // a client that may run the transform but not read the secret's folder, as the CLI
        UseClient(clientUid);
        var response = await Handler.HandleAsync(new ExecuteTransformRequest("t", "TOKEN"));

        await Assert.That(response.Success).IsFalse();
        await Assert.That(response.Output).DoesNotContain("p@ss");
    }

    private async Task CreateSecretAsync(string value)
    {
        var web = await ServiceProvider.EnsureFolderAsync("Apps/Web");

        var createSecret = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        await createSecret.HandleAsync(new CreateSecretRequest(web, "Password", value));
    }

    private async Task CreateTransformAsync(string name, params CreateTransformRequest.TransformStep[] steps)
    {
        await ServiceProvider.CreateTransformAsync(name, steps);
    }

    private async Task GrantClientReadAsync(Guid clientUid, string folderName)
    {
        var folderUid = await ServiceProvider.EnsureFolderAsync(folderName);
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    folderUid,
                    [new PermissionUpdateItem(null, clientUid, PermissionType.Client, PermissionLevel.Read)]
                )
            );
    }

    private static CreateTransformRequest.TransformStep TextStep(string expression, string value) =>
        new(
            "text",
            TransformsGlobals.HandlerNames.Text,
            new Dictionary<string, string?> { ["Expression"] = expression, ["Value"] = value }
        );
}
