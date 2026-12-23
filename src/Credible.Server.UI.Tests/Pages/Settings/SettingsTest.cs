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
            .IsEquivalentTo(["Authentication", "Email", "Secrets"]);
        await Assert.That(Source(component, "A:AllowRegistration")).IsEqualTo("default");
        await Assert.That(Source(component, "E:FromAddress")).IsEqualTo("database");
        await Assert.That(Source(component, "E:FromName")).IsEqualTo("environment");

        // pinned by the environment: can't be changed
        await Assert.That(Input(component, "From name").Instance.Disabled).IsTrue();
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
    public async Task ActionBar_IsAFooterBelowTheCards_AndShowsTheUnsavedChanges()
    {
        var component = RenderPage();
        var bar = component.Find("[data-action-bar]");

        // a footer below the scrolling cards, not part of them
        await Assert.That(bar.ClassList).Contains("settings-action-bar");
        await Assert.That(bar.ParentElement!.QuerySelector(".settings-cards [data-group]")).IsNotNull();
        await Assert.That(bar.Closest(".settings-cards")).IsNull();
        await Assert
            .That(bar.QuerySelectorAll("fluent-button").Select(b => b.TextContent.Trim()))
            .IsEquivalentTo(["Save", "Discard changes"]);
        await Assert.That(Unsaved(component)).IsEqualTo("No unsaved changes");

        await component.InvokeAsync(() =>
            Input(component, "From address").Instance.ValueChanged.InvokeAsync("new@example.com")
        );
        await Assert.That(Unsaved(component)).IsEqualTo("1 unsaved change");

        await component.InvokeAsync(() =>
            Switch(component, "Allow registration").Instance.ValueChanged.InvokeAsync(true)
        );
        await Assert.That(Unsaved(component)).IsEqualTo("2 unsaved changes");

        _ = component.FindAll("fluent-button").Single(b => b.TextContent.Trim() == "Discard changes").ClickAsync(new());
        await component.WaitForStateAsync(() => Unsaved(component) == "No unsaved changes");
        await Assert.That(Input(component, "From address").Instance.Value).IsEqualTo("db@example.com");
    }

    [Test]
    public async Task EmailProvider_ShowsOnlyItsOwnSettings_AndTheOthersKeepTheirValues()
    {
        var component = RenderPage();

        // SendGrid: its API key, not the SMTP settings
        await Assert.That(component.FindAll("[data-key='E:ApiKey']")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[data-key='E:EnableSsl']")).IsEmpty();

        await component.InvokeAsync(() => Input(component, "API key").Instance.ValueChanged.InvokeAsync("SG.new"));
        await component.InvokeAsync(() => Select(component, "Provider").Instance.ValueChanged.InvokeAsync("Smtp"));

        await Assert.That(component.FindAll("[data-key='E:ApiKey']")).IsEmpty();
        await Assert.That(component.FindAll("[data-key='E:EnableSsl']")).Count().IsEqualTo(1);
        // the key entered isn't saved while it doesn't apply
        await Assert.That(Unsaved(component)).IsEqualTo("1 unsaved change");

        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => _api.Puts.Count == 1);
        await Assert.That(_api.Puts.Single().Changes).IsEquivalentTo([new RuntimeSettingChange("E:Provider", "Smtp")]);
    }

    [Test]
    public async Task Choice_ShowsNames_NotTheStoredValues()
    {
        var component = RenderPage();

        await Assert
            .That(component.FindAll("[data-key='E:Provider'] fluent-option").Select(o => o.TextContent.Trim()))
            .IsEquivalentTo(["SMTP", "SendGrid"]);
        await Assert.That(component.Markup).Contains("Resetting goes back to SMTP.");
    }

    [Test]
    public async Task Duration_IsANumberWithAUnit()
    {
        var component = RenderPage();
        var timeout = Input(component, "Timeout");

        await Assert.That(timeout.Instance.Value).IsEqualTo("10");
        await Assert.That(timeout.Instance.TextInputType).IsEqualTo(TextInputType.Number);
        await Assert.That(Select(component, "Timeout unit").Instance.Value).IsEqualTo("seconds");

        await component.InvokeAsync(() => timeout.Instance.ValueChanged.InvokeAsync("1.5"));
        await component.InvokeAsync(() =>
            Select(component, "Timeout unit").Instance.ValueChanged.InvokeAsync("minutes")
        );
        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => _api.Puts.Count == 1);
        await Assert
            .That(_api.Puts.Single().Changes)
            .IsEquivalentTo([new RuntimeSettingChange("E:Timeout", "00:01:30")]);
    }

    [Test]
    public async Task ByteSize_IsShownInTheLargestWholeUnit()
    {
        var component = RenderPage();

        await Assert.That(Input(component, "Maximum file size").Instance.Value).IsEqualTo("10");
        await Assert.That(Select(component, "Maximum file size unit").Instance.Value).IsEqualTo("MB");
        await Assert.That(component.Markup).Contains("Resetting goes back to 5 MB.");

        await component.InvokeAsync(() =>
            Input(component, "Maximum file size").Instance.ValueChanged.InvokeAsync("512")
        );
        await component.InvokeAsync(() =>
            Select(component, "Maximum file size unit").Instance.ValueChanged.InvokeAsync("KB")
        );
        _ = SaveButton(component).ClickAsync(new());

        await component.WaitForStateAsync(() => _api.Puts.Count == 1);
        await Assert
            .That(_api.Puts.Single().Changes)
            .IsEquivalentTo([new RuntimeSettingChange("S:MaxFileSize", "524288")]);
    }

    [Test]
    public async Task ByteSize_Reset_ShowsTheDefaultInItsUnit()
    {
        var component = RenderPage();

        _ = FindByLabel(component, "Reset Maximum file size").ClickAsync(new());

        await component.WaitForStateAsync(() => Source(component, "S:MaxFileSize") == "reset");
        await Assert.That(Input(component, "Maximum file size").Instance.Value).IsEqualTo("5");
        await Assert.That(Select(component, "Maximum file size unit").Instance.Value).IsEqualTo("MB");
    }

    [Test]
    [Arguments("")]
    [Arguments("-1")]
    [Arguments("ten")]
    public async Task InvalidAmount_ShowsAnError_AndCantBeSaved(string amount)
    {
        var component = RenderPage();

        await component.InvokeAsync(() => Input(component, "Timeout").Instance.ValueChanged.InvokeAsync(amount));

        await Assert.That(Input(component, "Timeout").Instance.Message).IsEqualTo("Enter a number of 0 or more.");
        await Assert.That(Unsaved(component)).IsEqualTo("1 unsaved change");
        await Assert.That(SaveButton(component).HasAttribute("disabled")).IsTrue();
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

    private static string Unsaved(IRenderedComponent<SettingsPage> component) =>
        component.Find("[data-unsaved]").TextContent.Trim();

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
                Value = "SendGrid",
                DefaultValue = "Smtp",
                HasValue = true,
                Source = RuntimeSettingSource.Database,
            },
            new RuntimeSetting("E:FromAddress", "Email", "From address", "The sender.", RuntimeSettingType.Text)
            {
                Value = "db@example.com",
                DefaultValue = "file@example.com",
                HasValue = true,
                Source = RuntimeSettingSource.Database,
            },
            new RuntimeSetting("E:FromName", "Email", "From name", "The sender's name.", RuntimeSettingType.Text)
            {
                Value = "Credible",
                HasValue = true,
                Source = RuntimeSettingSource.Environment,
            },
            new RuntimeSetting(
                "E:Timeout",
                "Email",
                "Timeout",
                "How long sending may take.",
                RuntimeSettingType.Duration
            )
            {
                Value = "00:00:10",
                DefaultValue = "00:00:10",
                HasValue = true,
                Source = RuntimeSettingSource.Default,
            },
            new RuntimeSetting("E:EnableSsl", "Email", "SMTP: use SSL", "Encrypted.", RuntimeSettingType.Boolean)
            {
                AppliesWhen = new RuntimeSettingCondition("E:Provider", "Smtp"),
                Value = "true",
                DefaultValue = "true",
                HasValue = true,
                Source = RuntimeSettingSource.Default,
            },
            new RuntimeSetting("E:ApiKey", "Email", "SendGrid: API key", "The key.", RuntimeSettingType.Text)
            {
                AppliesWhen = new RuntimeSettingCondition("E:Provider", "SendGrid"),
                IsSensitive = true,
                HasValue = true,
                Source = RuntimeSettingSource.Database,
            },
            new RuntimeSetting(
                "S:MaxFileSize",
                "Secrets",
                "Maximum file size",
                "The largest file.",
                RuntimeSettingType.ByteSize
            )
            {
                Value = "10485760",
                DefaultValue = "5242880",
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
