using System.Net;
using System.Net.Http.Json;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Account;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Tests.Utilities;

public class PermissionsServiceTest
{
    [Test]
    public async Task LoadsThePermissionsOnce()
    {
        var handler = new PermissionsHandler(HttpStatusCode.OK);
        var service = new PermissionsService(
            new HttpClient(handler) { BaseAddress = new Uri("https://server/api/v1/") }
        );

        var first = await service.GetAsync();
        var second = await service.GetAsync();

        await Assert.That(handler.Requests).IsEqualTo(1);
        await Assert.That(second).IsSameReferenceAs(first);
        await Assert.That(first.IsAdmin).IsFalse();
        await Assert.That(first.CanRead(PermissionArea.Transforms)).IsTrue();
        await Assert.That(first.CanWrite(PermissionArea.Transforms)).IsFalse();
        await Assert.That(first.CanRead(PermissionArea.Clients)).IsFalse();
    }

    [Test]
    public async Task FailedLoad_GrantsNothingAndTriesAgain()
    {
        var handler = new PermissionsHandler(HttpStatusCode.InternalServerError);
        var service = new PermissionsService(
            new HttpClient(handler) { BaseAddress = new Uri("https://server/api/v1/") }
        );

        var permissions = await service.GetAsync();
        await service.GetAsync();

        await Assert.That(permissions).IsSameReferenceAs(UserPermissions.None);
        await Assert.That(handler.Requests).IsEqualTo(2);
    }

    [Test]
    public async Task Admin_CanDoEverything()
    {
        var permissions = new UserPermissions(true, new Dictionary<PermissionArea, PermissionLevel>());

        await Assert.That(Enum.GetValues<PermissionArea>()).All().Satisfy(a => a.Satisfies(permissions.CanWrite));
    }

    private sealed class PermissionsHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Requests++;
            var response = new HttpResponseMessage(statusCode);
            if (statusCode == HttpStatusCode.OK && request.RequestUri!.AbsolutePath == "/api/v1/Account/Permissions")
            {
                response.Content = JsonContent.Create(
                    new AccountPermissionsResponse(
                        false,
                        [new AreaPermission(PermissionArea.Transforms, PermissionLevel.Read)]
                    ),
                    GeneratedJsonContext.Default.AccountPermissionsResponse
                );
            }

            return Task.FromResult(response);
        }
    }
}
