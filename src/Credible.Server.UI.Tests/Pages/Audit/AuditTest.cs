using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using AuditPage = Credible.Server.UI.Pages.Audit.Audit;

namespace Credible.Server.UI.Tests.Pages.Audit;

public class AuditTest : UiTest
{
    private const string DeletedUserId = "3f2b7c1e-0000-4000-8000-000000000001";

    public AuditTest()
    {
        Context.Services.AddSingleton(
            new HttpClient(new AuditHandler()) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task ShowsTheNameOfTheUser_OrItsIdIfItHasNone()
    {
        UsePermissions((PermissionArea.Audit, PermissionLevel.Read));

        var component = Render<AuditPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("alice@example.com"));

        // the ID is in the tooltip
        await Assert.That(component.Find("[title='user-1']").TextContent).IsEqualTo("alice@example.com");
        await Assert.That(component.Find($"[title='{DeletedUserId}']").TextContent).IsEqualTo(DeletedUserId);
    }

    private sealed class AuditHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(
                        new ListResponse<AuditListItem>(
                            2,
                            [
                                new AuditListItem(
                                    DateTimeOffset.UtcNow,
                                    "Create",
                                    "user-1",
                                    "Secret",
                                    null,
                                    null,
                                    null,
                                    null,
                                    "alice@example.com"
                                ),
                                new AuditListItem(
                                    DateTimeOffset.UtcNow,
                                    "Delete",
                                    DeletedUserId,
                                    "Folder",
                                    null,
                                    null,
                                    null,
                                    null
                                ),
                            ]
                        )
                    ),
                }
            );
    }
}
