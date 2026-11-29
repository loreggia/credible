using System.Net;
using Credible.Server.UI.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Components;

public class PermissionSelectionTest : UiTest
{
    private static readonly Guid ClientUid = Guid.NewGuid();
    private static readonly Guid FolderUid = Guid.NewGuid();
    private static readonly EnvironmentListItem Production = new(Guid.NewGuid(), "production", null, 2);
    private static readonly EnvironmentListItem Staging = new(Guid.NewGuid(), "staging", null, 1);

    private readonly ApiHandler _api = new();
    private IEnumerable<Permission>? _permissions;

    public PermissionSelectionTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task ShowsTheEnvironmentsAPermissionIsLimitedTo()
    {
        var component = RenderSelection();

        var select = EnvironmentSelect(component);
        await Assert.That(select.Instance.SelectedItems.Select(e => e.Name)).IsEquivalentTo(["staging"]);
        await Assert.That(select.Instance.Placeholder).IsEqualTo("All environments");
        await Assert.That(select.Instance.Items!.Select(e => e.Name)).IsEquivalentTo(["staging", "production"]);
    }

    [Test]
    public async Task ChangingTheEnvironments_UpdatesThePermission()
    {
        var component = RenderSelection();

        await component.InvokeAsync(() =>
            EnvironmentSelect(component).Instance.SelectedItemsChanged.InvokeAsync([Staging, Production])
        );

        var permission = _permissions!.Single();
        await Assert.That(permission.EnvironmentUids).IsEquivalentTo([Staging.Uid, Production.Uid]);

        // none selected: every environment
        await component.InvokeAsync(() => EnvironmentSelect(component).Instance.SelectedItemsChanged.InvokeAsync([]));
        await Assert.That(_permissions!.Single().EnvironmentUids).IsEmpty();
    }

    [Test]
    public async Task WithoutEnvironments_ShowsNoEnvironmentSelect()
    {
        _api.Environments = [];
        var component = RenderSelection();

        await Assert.That(component.FindComponents<FluentSelect<EnvironmentListItem, Guid>>()).IsEmpty();
    }

    private IRenderedComponent<PermissionSelection> RenderSelection()
    {
        var component = Render<PermissionSelection>(p =>
            p.Add(c => c.FolderUid, FolderUid)
                .Add(c => c.Permissions, _permissions)
                .Add(c => c.PermissionsChanged, permissions => _permissions = permissions?.ToList())
        );
        component.WaitForElement("[data-permission]");
        component.WaitForState(() =>
            _api.Environments.Count == 0
            || component.FindComponents<FluentSelect<EnvironmentListItem, Guid>>().Count > 0
        );
        return component;
    }

    private static IRenderedComponent<FluentSelect<EnvironmentListItem, Guid>> EnvironmentSelect(
        IRenderedComponent<PermissionSelection> component
    ) =>
        component
            .FindComponents<FluentSelect<EnvironmentListItem, Guid>>()
            .Single(c => c.Instance.AriaLabel == "Environments of ci-client");

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<EnvironmentListItem> Environments { get; set; } = [Staging, Production];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri!.AbsolutePath;
            HttpContent content;
            if (path.EndsWith("/Environments", StringComparison.Ordinal))
            {
                content = JsonContent.Create(new ListResponse<EnvironmentListItem>(Environments.Count, Environments));
            }
            else
            {
                PermissionListItem[] permissions =
                [
                    new(
                        Guid.NewGuid(),
                        PermissionType.Client,
                        ClientUid,
                        "ci-client",
                        PermissionLevel.Read,
                        [Staging.Uid]
                    ),
                ];
                content = JsonContent.Create(new ListResponse<PermissionListItem>(permissions.Length, permissions));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
