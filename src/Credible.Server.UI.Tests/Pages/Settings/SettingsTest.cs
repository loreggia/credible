using System.Collections.Concurrent;
using System.Net;
using AngleSharp.Dom;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using SettingsPage = Credible.Server.UI.Pages.Settings.Settings;

namespace Credible.Server.UI.Tests.Pages.Settings;

public class SettingsTest : UiTest
{
    private readonly ApiHandler _api = new();

    public SettingsTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task ShowsTheSettingsByGroup_WithTheirSource()
    {
        var component = RenderPage();

        await Assert
            .That(component.FindAll("[data-group]").Select(g => g.GetAttribute("data-group") ?? ""))
            .IsEquivalentTo(["Authentication", "Email"]);
        await Assert.That(Source(component, "A:AllowRegistration")).IsEqualTo("default");
        await Assert.That(Source(component, "E:FromAddress")).IsEqualTo("database");
        await Assert.That(Source(component, "E:Provider")).IsEqualTo("environment");

        // pinned by the environment: can't be changed
        await Assert.That(Select(component, "Provider").Instance.Disabled).IsTrue();
        await Assert.That(component.Markup).Contains("Resetting goes back to file@example.com.");
    }

    [Test]
    public async Task Save_SendsOnlyTheChangedSettings()
    {
        var component = RenderPage();
        await Assert.That(SaveButton(component).HasAttribute("disabled")).IsTrue();

        await component.InvokeAsync(() =>
            Switch(component, "Allow registration").Instance.ValueChanged.InvokeAsync(true)
        );
        await component.InvokeAsync(() =>
            Input(component, "From address").Instance.ValueChanged.InvokeAsync("new@example.com")
        );

        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => _api.Puts.Count == 1);
        var request = _api.Puts.Single();
        await Assert
            .That(request.Changes)
            .IsEquivalentTo([
                new RuntimeSettingChange("A:AllowRegistration", "true"),
                new RuntimeSettingChange("E:FromAddress", "new@example.com"),
            ]);
        await component.WaitForStateAsync(() => ToastMessages.Contains("Changes saved."));
    }

    [Test]
    public async Task Reset_SendsNull_ForTheSetting()
    {
        var component = RenderPage();

        _ = FindByLabel(component, "Reset From address").ClickAsync(new());
        await component.WaitForStateAsync(() => Source(component, "E:FromAddress") == "reset");
        await Assert.That(Input(component, "From address").Instance.Value).IsEqualTo("file@example.com");

        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => _api.Puts.Count == 1);
        await Assert.That(_api.Puts.Single().Changes).IsEquivalentTo([new RuntimeSettingChange("E:FromAddress", null)]);
    }

    [Test]
    public async Task SensitiveSetting_ShowsNoValue_AndIsSentOnlyWhenEntered()
    {
        var component = RenderPage();
        var apiKey = Input(component, "API key");

        await Assert.That(apiKey.Instance.Value).IsNull();
        await Assert.That(apiKey.Instance.Placeholder).IsEqualTo("Set; enter a new value to change it");
        await Assert.That(component.Markup).DoesNotContain("SG.");

        await component.InvokeAsync(() => apiKey.Instance.ValueChanged.InvokeAsync("SG.new"));
        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => _api.Puts.Count == 1);
        await Assert.That(_api.Puts.Single().Changes).IsEquivalentTo([new RuntimeSettingChange("E:ApiKey", "SG.new")]);
    }

    [Test]
    public async Task Save_ShowsTheServersErrors()
    {
        _api.Error = new ErrorResponse(
            "The settings are invalid.",
            [new ErrorDetail("The SendGrid API key is required.")]
        );
        var component = RenderPage();

        await component.InvokeAsync(() =>
            Input(component, "From address").Instance.ValueChanged.InvokeAsync("x@example.com")
        );
        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => FormErrorText(component) != null);
        await Assert.That(FormErrorText(component)).Contains("The SendGrid API key is required.");
    }

    [Test]
    public async Task NonAdministrators_DontSeeTheSettings()
    {
        UsePermissions((PermissionArea.Users, PermissionLevel.Write));

        var component = Render<SettingsPage>();

        await component.WaitForStateAsync(() => component.Markup.Contains("You don't have access to this page."));
        await Assert.That(_api.Gets).IsEqualTo(0);
    }

    private IRenderedComponent<SettingsPage> RenderPage()
    {
        var component = Render<SettingsPage>();
        component.WaitForElement("[data-group]");
        return component;
    }

    private static IElement SaveButton(IRenderedComponent<SettingsPage> component) =>
        component.FindAll("fluent-button").Single(b => b.TextContent.Trim() == "Save");

    private static string? Source(IRenderedComponent<SettingsPage> component, string key) =>
        component.Find($"[data-key='{key}'] [data-source]").GetAttribute("data-source");

    private static IRenderedComponent<FluentTextInput> Input(
        IRenderedComponent<SettingsPage> component,
        string label
    ) => component.FindComponents<FluentTextInput>().Single(c => c.Instance.AriaLabel!.Contains(label));

    private static IRenderedComponent<FluentSwitch> Switch(IRenderedComponent<SettingsPage> component, string label) =>
        component.FindComponents<FluentSwitch>().Single(c => c.Instance.AriaLabel == label);

    private static IRenderedComponent<FluentSelect<string, string>> Select(
        IRenderedComponent<SettingsPage> component,
        string label
    ) => component.FindComponents<FluentSelect<string, string>>().Single(c => c.Instance.AriaLabel == label);

    private sealed class ApiHandler : HttpMessageHandler
    {
        private static readonly RuntimeSettingsResponse Response = new([
            new RuntimeSetting(
                "A:AllowRegistration",
                "Authentication",
                "Allow registration",
                "Visitors register.",
                RuntimeSettingType.Boolean
            )
            {
                Value = "false",
                DefaultValue = "false",
                HasValue = true,
                Source = RuntimeSettingSource.Default,
            },
            new RuntimeSetting("E:Provider", "Email", "Provider", "How mails are sent.", RuntimeSettingType.Choice)
            {
                Choices = ["Smtp", "SendGrid"],
                Value = "Smtp",
                HasValue = true,
                Source = RuntimeSettingSource.Environment,
            },
            new RuntimeSetting("E:FromAddress", "Email", "From address", "The sender.", RuntimeSettingType.Text)
            {
                Value = "db@example.com",
                DefaultValue = "file@example.com",
                HasValue = true,
                Source = RuntimeSettingSource.Database,
            },
            new RuntimeSetting("E:ApiKey", "Email", "SendGrid: API key", "The key.", RuntimeSettingType.Text)
            {
                IsSensitive = true,
                HasValue = true,
                Source = RuntimeSettingSource.Database,
            },
        ]);

        public ErrorResponse? Error { get; set; }

        public int Gets { get; private set; }

        public ConcurrentQueue<UpdateRuntimeSettingsRequest> Puts { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.Method == HttpMethod.Put)
            {
                Puts.Enqueue(
                    (
                        await request.Content!.ReadFromJsonAsync(
                            GeneratedJsonContext.Default.UpdateRuntimeSettingsRequest,
                            cancellationToken
                        )
                    )!
                );
                if (Error != null)
                {
                    return new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        Content = JsonContent.Create(Error, GeneratedJsonContext.Default.ErrorResponse),
                    };
                }
            }
            else
            {
                Gets++;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Response, GeneratedJsonContext.Default.RuntimeSettingsResponse),
            };
        }
    }
}
