using System.Globalization;
using System.Net;
using Credible.Server.UI.Components;
using Credible.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Components;

public class LanguageSelectorTest : UiTest
{
    private readonly BunitJSModuleInterop _module;
    private readonly ApiHandler _api = new();

    public LanguageSelectorTest()
    {
        Context.AddAuthorization();
        _module = Context.JSInterop.SetupModule("./js/Culture.js");
        _module.Setup<string?>("getChosen").SetResult("de");
        _module.SetupVoid("choose", _ => true).SetVoidResult();
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://localhost/api/v1/") });
    }

    [Test]
    public async Task ShowsTheChosenLanguage()
    {
        var component = Render<LanguageSelector>();

        var items = component.FindAll("fluent-menu-item");
        string[] names = ["Automatic", .. Languages.All.Select(l => l.Name)];
        await Assert.That(items.Select(i => i.TextContent.Trim())).IsEquivalentTo(names);
        await Assert
            .That(items.Where(i => i.HasAttribute("checked")).Select(i => i.Id!))
            .IsEquivalentTo(["language-de"]);
    }

    [Test]
    public async Task SignedOut_ChoosesInTheBrowserOnly()
    {
        var component = Render<LanguageSelector>();

        await ChooseAsync(component, "language-en");

        await Assert.That(_api.Requests).IsEmpty();
        await Assert.That(ChosenLanguage()).IsEqualTo("en");
    }

    [Test]
    public async Task SignedIn_SavesTheLanguageToTheAccount()
    {
        Context.AddAuthorization().SetAuthorized("user@localhost");
        var component = Render<LanguageSelector>();

        await ChooseAsync(component, "language-automatic");

        await Assert.That(_api.Requests).IsEquivalentTo(["PUT /api/v1/Account/Language {\"language\":null}"]);
        await Assert.That(ChosenLanguage()).IsNull();
    }

    [Test]
    public async Task SavingFails_KeepsTheLanguage()
    {
        _api.Status = HttpStatusCode.InternalServerError;
        Context.AddAuthorization().SetAuthorized("user@localhost");
        var component = Render<LanguageSelector>();

        await ChooseAsync(component, "language-en");

        await Assert.That(ToastMessages).IsEquivalentTo(["The language couldn't be saved to your account."]);
        _module.VerifyNotInvoke("choose");
    }

    [Test]
    public async Task UnknownItem_IsIgnored()
    {
        Context.AddAuthorization().SetAuthorized("user@localhost");
        var component = Render<LanguageSelector>();

        // not through an item, as those raise the event only for their own ID
        var menu = component.FindComponent<FluentMenu>().Instance;
        await component.InvokeAsync(() =>
            menu.OnCheckedChanged.InvokeAsync(new MenuItemEventArgs { Id = "unknown", Checked = true })
        );

        await Assert.That(_api.Requests).IsEmpty();
        _module.VerifyNotInvoke("choose");
    }

    [Test]
    public async Task Texts_AreInTheCurrentLanguage()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-CH");

        var component = Render<LanguageSelector>();

        await Assert.That(component.Find("#language-automatic").TextContent.Trim()).IsEqualTo("Automatisch");
    }

    private object? ChosenLanguage() => _module.VerifyInvoke("choose").Arguments.Single();

    private static Task ChooseAsync(IRenderedComponent<LanguageSelector> component, string id)
    {
        var item = component.Find($"#{id}");
        return item.TriggerEventAsync(
            "onmenuitemchange",
            new MenuItemEventArgs
            {
                Id = id,
                Text = item.TextContent.Trim(),
                Checked = true,
            }
        );
    }

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var content = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add($"{request.Method} {request.RequestUri!.AbsolutePath} {content}");
            return new HttpResponseMessage(Status);
        }
    }
}
