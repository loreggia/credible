using System.Collections.Concurrent;
using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using EnvironmentsPage = Credible.Server.UI.Pages.Environments.Environments;

namespace Credible.Server.UI.Tests.Pages.Environments;

/// <summary>
/// Deleting an environment that has overridden secret values asks again before deleting them too.
/// </summary>
public class DeleteEnvironmentTest : UiTest
{
    private static readonly Guid Uid = Guid.NewGuid();

    private readonly ApiHandler _api = new();

    public DeleteEnvironmentTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
        UsePermissions((PermissionArea.Environments, PermissionLevel.Write));
    }

    [Test]
    public async Task WithOverrides_AsksAgain_ThenDeletesWithForce()
    {
        _api.HasOverrides = true;

        var component = Render<EnvironmentsPage>();
        component.WaitForElement("[aria-label='More actions']");

        // not awaited: the click's handler waits for the confirmations
        _ = ClickMenuItemAsync(FindMenuItems(component, "Delete").Single());
        Confirm("Are you sure");
        Confirm("Delete overridden values");

        component.WaitForState(() => _api.Deletes.Count == 2);
        await Assert
            .That(_api.Deletes)
            .IsEquivalentTo([$"/api/v1/Environments/{Uid}", $"/api/v1/Environments/{Uid}?force=true"]);
    }

    [Test]
    public async Task WithoutOverrides_DeletesWithoutForce()
    {
        var component = Render<EnvironmentsPage>();
        component.WaitForElement("[aria-label='More actions']");

        _ = ClickMenuItemAsync(FindMenuItems(component, "Delete").Single());
        Confirm("Are you sure");

        component.WaitForState(() => _api.Deletes.Count == 1);
        await Assert.That(_api.Deletes).IsEquivalentTo([$"/api/v1/Environments/{Uid}"]);
        await Assert.That(Providers.Markup).DoesNotContain("Delete overridden values");
    }

    /// <summary>
    /// Waits for the confirmation that contains <paramref name="text"/> and clicks its Delete button.
    /// </summary>
    private void Confirm(string text)
    {
        Providers.WaitForState(() => Providers.Markup.Contains(text) && FindConfirmButton() != null);
        _ = FindConfirmButton()!.ClickAsync(new());
        Providers.WaitForState(() => !Providers.Markup.Contains(text));
    }

    private AngleSharp.Dom.IElement? FindConfirmButton() =>
        Providers.FindAll("fluent-button, button").LastOrDefault(b => b.TextContent.Trim() == "Delete");

    private sealed class ApiHandler : HttpMessageHandler
    {
        public ConcurrentQueue<string> Deletes { get; } = new();

        public bool HasOverrides { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.Method == HttpMethod.Delete)
            {
                Deletes.Enqueue(request.RequestUri!.PathAndQuery);
                var conflict = HasOverrides && !request.RequestUri.Query.Contains("force=true");
                return Task.FromResult(new HttpResponseMessage(conflict ? HttpStatusCode.Conflict : HttpStatusCode.OK));
            }

            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(
                        new ListResponse<EnvironmentListItem>(1, [new EnvironmentListItem(Uid, "staging", null, 1)]),
                        GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                    ),
                }
            );
        }
    }
}
