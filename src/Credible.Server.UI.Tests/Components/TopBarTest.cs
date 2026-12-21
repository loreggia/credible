using System.Net;
using Credible.Server.UI.Components;
using Credible.Shared.Models.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.UI.Tests.Components;

public class TopBarTest : UiTest
{
    private readonly List<HttpRequestMessage> _requests = [];
    private Func<HttpResponseMessage> _settingsResponse = () => new HttpResponseMessage(HttpStatusCode.NotFound);

    public TopBarTest()
    {
        Context.AddAuthorization();
        var handler = new SettingsHandler(request =>
        {
            _requests.Add(request);
            return request.RequestUri!.AbsolutePath == "/api/v1/Settings"
                ? _settingsResponse()
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        Context.Services.AddSingleton<IHttpClientFactory>(new ClientFactory(handler));
    }

    [Test]
    public async Task RegistrationDisabled_HidesRegister()
    {
        RespondWith(new ServerSettingsResponse(RegistrationEnabled: false));

        var component = Render<TopBar>();

        await Assert.That(_requests).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[href='/authentication/register']")).IsEmpty();
        await Assert.That(component.FindAll("[href='/authentication/login']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task RegistrationEnabled_ShowsRegister()
    {
        RespondWith(new ServerSettingsResponse(RegistrationEnabled: true));

        var component = Render<TopBar>();

        component.WaitForElement("[href='/authentication/register']");
        await Assert.That(component.FindAll("[href='/authentication/login']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task SettingsUnavailable_HidesRegister()
    {
        var component = Render<TopBar>();

        await Assert.That(_requests).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[href='/authentication/register']")).IsEmpty();
    }

    [Test]
    public async Task SignedOut_OffersToLogIn()
    {
        var component = Render<TopBar>();

        await Assert.That(component.Find("[href='/authentication/login']").TextContent.Trim()).IsEqualTo("Log in");
    }

    [Test]
    public async Task SignedIn_TheMenuAndItsPopoverShowTheSameInitials()
    {
        Context.AddAuthorization().SetAuthorized("lucas.loreggia@example.com");

        var component = Render<TopBar>();

        var initials = component.FindAll("[initials]").Select(e => e.GetAttribute("initials")!).ToList();
        await Assert.That(initials).Count().IsGreaterThanOrEqualTo(2);
        await Assert.That(initials.Distinct()).IsEquivalentTo(["LL"]);
    }

    private void RespondWith(ServerSettingsResponse settings) =>
        _settingsResponse = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(settings) };

    private sealed class ClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;

        public ClientFactory(HttpMessageHandler handler)
        {
            _handler = handler;
        }

        public HttpClient CreateClient(string name) =>
            name == TopBar.UnauthenticatedClient
                ? new HttpClient(_handler, disposeHandler: false) { BaseAddress = new Uri("https://server/api/v1/") }
                : throw new InvalidOperationException($"The TopBar must use the unauthenticated client, not '{name}'.");
    }

    private sealed class SettingsHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public SettingsHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(_respond(request));
    }
}
