using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using Credible.Server.UI.Components;
using Credible.Server.UI.Pages.Environments.Models;
using Credible.Server.UI.Resources;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;
using EnvironmentsPage = Credible.Server.UI.Pages.Environments.Environments;

namespace Credible.Server.UI.Tests.Pages.Environments;

public class EnvironmentsTest : UiTest
{
    private static readonly Guid Staging = Guid.NewGuid();
    private static readonly Guid Production = Guid.NewGuid();
    private readonly ApiHandler _api = new();

    public EnvironmentsTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task Subtitle_ShowsTheOptionAsCode()
    {
        var component = Render<EnvironmentsPage>();

        await Assert.That(component.Find("[data-testid='page-subtitle'] code").TextContent).IsEqualTo("--environment");
    }

    [Test]
    public async Task Write_ShowsTheButtonsThatChangeEnvironments()
    {
        UsePermissions((PermissionArea.Environments, PermissionLevel.Write));

        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='Edit']");

        await Assert.That(component.Markup).Contains("Create environment");
        await Assert.That(FindMenuItems(component, "Delete")).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Create_OpensASidePanel_WithACreateButton()
    {
        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='Edit']");

        _ = component
            .FindAll("fluent-button")
            .Single(b => b.TextContent.Trim() == "Create environment")
            .ClickAsync(new());
        await Providers.WaitForElementAsync("form");

        await Assert.That(Providers.FindAll("fluent-drawer form")).Count().IsEqualTo(1);
        await Assert
            .That(Providers.FindAll("fluent-button[type='submit']").Single().TextContent.Trim())
            .IsEqualTo("Create");
    }

    [Test]
    public async Task WithoutWrite_ListsTheEnvironmentsReadOnly()
    {
        UsePermissions();

        var component = Render<EnvironmentsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("production"));

        await Assert.That(component.Markup).Contains("staging");
        await Assert.That(component.Markup).DoesNotContain("Create environment");
        await Assert.That(component.FindAll("[aria-label='Edit']")).IsEmpty();
        await Assert.That(component.FindAll("[aria-label='Delete']")).IsEmpty();
    }

    [Test]
    public async Task Move_SendsTheOffset_AndRefreshesTheList()
    {
        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='More actions']");
        var listCount = _api.ListCount;

        await ClickMenuItemAsync(FindMenuItems(component, "Move down")[0]);
        await ClickMenuItemAsync(FindMenuItems(component, "Move up")[1]);

        await Assert
            .That(_api.Moves)
            .IsEquivalentTo([new MoveEnvironmentRequest(Staging, 1), new MoveEnvironmentRequest(Production, -1)]);
        await Assert.That(_api.ListCount).IsEqualTo(listCount + 2);
        // the list shows the result
        await Assert.That(ToastMessages).IsEmpty();
    }

    [Test]
    public async Task Move_ThatFails_ShowsAnError()
    {
        _api.MoveStatus = HttpStatusCode.NotFound;
        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='More actions']");

        await ClickMenuItemAsync(FindMenuItems(component, "Move down")[0]);

        await Assert.That(ToastMessages).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Move_IsDisabledAtTheEnds_AndWhileSearching()
    {
        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='More actions']");

        bool[] Disabled(string text) =>
            FindMenuItems(component, text).Select(i => i.HasAttribute("disabled")).ToArray();

        await Assert.That(Disabled("Move up")).IsEquivalentTo(new[] { true, false }, CollectionOrdering.Matching);
        await Assert.That(Disabled("Move down")).IsEquivalentTo(new[] { false, true }, CollectionOrdering.Matching);

        var search = component.FindComponent<GridToolbar>();
        await component.InvokeAsync(() => search.Instance.SearchValueChanged.InvokeAsync("o"));

        await Assert.That(Disabled("Move up").Concat(Disabled("Move down")).All(d => d)).IsTrue();
    }

    [Test]
    public async Task ShowsTheTextsInTheUsersLanguage()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");

        var component = Render<EnvironmentsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("production"));

        await Assert.That(component.Find("h1").TextContent).IsEqualTo("Umgebungen");
        await Assert.That(component.Find("[data-testid='page-subtitle']").TextContent).StartsWith("Secrets können");
        await Assert.That(FindMenuItems(component, "Nach oben")).IsNotEmpty();
    }

    [Test]
    [Arguments("en", null, "Enter a name.")]
    [Arguments("de", null, "Geben Sie einen Namen ein.")]
    [Arguments(
        "de",
        "1234567890123456789012345678901234567890123456789012345678901234567890",
        "Verwenden Sie höchstens 64 Zeichen."
    )]
    [Arguments("de", "a b", "Verwenden Sie Buchstaben (A–Z)")]
    public async Task ValidationMessages_AreInTheUsersLanguage(string language, string? name, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        var model = new EnvironmentModel { Name = name };
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        await Assert.That(results.Single().ErrorMessage!).StartsWith(expected);
    }

    [Test]
    public async Task Selection_OffersTheDefaultAndEachEnvironment()
    {
        var component = Render<EnvironmentSelection>();
        await component.WaitForStateAsync(() => component.Markup.Contains("production"));

        await Assert.That(component.Markup).Contains(CommonTexts.DefaultEnvironment);
        await Assert.That(component.Markup).Contains("staging");
    }

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MoveEnvironmentRequest> Moves { get; } = [];

        public HttpStatusCode MoveStatus { get; set; } = HttpStatusCode.OK;

        public int ListCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/Move"))
            {
                var move = await request.Content!.ReadFromJsonAsync(
                    GeneratedJsonContext.Default.MoveEnvironmentRequest,
                    cancellationToken
                );
                Moves.Add(move!);
                return new HttpResponseMessage(MoveStatus);
            }

            ListCount++;
            return (
                request.RequestUri!.AbsolutePath == "/api/v1/Environments"
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<EnvironmentListItem>(
                                2,
                                [
                                    new EnvironmentListItem(Staging, "staging", null),
                                    new EnvironmentListItem(Production, "production", "Live"),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                        ),
                    }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
            );
        }
    }
}
