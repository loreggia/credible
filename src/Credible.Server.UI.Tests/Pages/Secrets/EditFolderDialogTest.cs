using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class EditFolderDialogTest : UiTest
{
    private static readonly ErrorResponse NameTaken = new("A folder named 'Test' already exists here.");

    private readonly SaveAnswer _save = new();

    public EditFolderDialogTest()
    {
        Context.Services.AddSingleton(new IconProvider());
        Context.Services.AddSingleton(
            new HttpClient(new FakeApi(this)) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task NewFolder_HasACreateButton()
    {
        var provider = await RenderDialogAsync(new Folder());

        await Assert.That(SubmitButtonText(provider)).IsEqualTo("Create");
    }

    [Test]
    public async Task SavedFolder_HasASaveButton()
    {
        var provider = await RenderDialogAsync(new Folder { Uid = Guid.NewGuid(), Name = "Apps" });

        await Assert.That(SubmitButtonText(provider)).IsEqualTo("Save");
    }

    [Test]
    public async Task CreateRefused_ShowsTheServersErrorInTheDialog()
    {
        _save.Error = NameTaken;

        var provider = await RenderDialogAsync(new Folder { Name = "Test" });
        await provider.Find("form").SubmitAsync();

        await provider.WaitForStateAsync(() => FormErrorText(provider) != null);
        await Assert.That(FormErrorText(provider)).IsEqualTo("A folder named 'Test' already exists here.");
        await Assert.That(ToastMessages).IsEmpty();
        // the dialog stays open, so the user can pick another name
        await Assert.That(provider.FindAll("form")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task RenameRefused_ShowsTheServersErrorInTheDialog()
    {
        _save.Error = NameTaken;

        var provider = await RenderDialogAsync(new Folder { Uid = Guid.NewGuid(), Name = "Test" });
        await provider.Find("form").SubmitAsync();

        await provider.WaitForStateAsync(() => FormErrorText(provider) != null);
        await Assert.That(FormErrorText(provider)).IsEqualTo("A folder named 'Test' already exists here.");
        await Assert.That(provider.FindAll("form")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Create_ClosesTheDialogAndConfirms()
    {
        var provider = await RenderDialogAsync(new Folder { Name = "Apps" });
        await provider.Find("form").SubmitAsync();

        await provider.WaitForStateAsync(() => provider.FindAll("form").Count == 0);
        await Assert.That(ToastMessages).IsEquivalentTo(["Changes saved."]);
    }

    private async Task<IRenderedComponent<FluentProviders>> RenderDialogAsync(Folder folder)
    {
        // as in the app: shown by the dialog service, rendered by the provider; the task completes when it's closed
        var provider = Providers;
        _ = provider.InvokeAsync(() =>
            Context
                .Services.GetRequiredService<IDialogService>()
                .ShowDialogAsync<EditFolderDialog>(options =>
                {
                    options.Header.Title = "Folder";
                    options.Parameters.Add(nameof(EditFolderDialog.Folder), folder);
                })
        );
        await provider.WaitForElementAsync("form");
        return provider;
    }

    private static string? SubmitButtonText(IRenderedComponent<FluentProviders> provider) =>
        provider.FindAll("fluent-button[type='submit']").SingleOrDefault()?.TextContent.Trim();

    private sealed class SaveAnswer
    {
        /// <summary>
        /// The error the server answers with, or null when saving succeeds.
        /// </summary>
        public ErrorResponse? Error { get; set; }
    }

    private sealed class FakeApi(EditFolderDialogTest test) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri!.AbsolutePath;
            var response = (request.Method.Method, path) switch
            {
                ("GET", "/api/v1/Environments") => Json(
                    JsonContent.Create(
                        new ListResponse<EnvironmentListItem>(0, []),
                        GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                    )
                ),
                ("GET", _) when path.EndsWith("/Permissions") => Json(
                    // read by the component without the generated context
                    JsonContent.Create(new ListResponse<PermissionListItem>(0, []))
                ),
                ("POST" or "PUT", _) when test._save.Error != null && !path.EndsWith("/Permissions") => new(
                    HttpStatusCode.BadRequest
                )
                {
                    Content = JsonContent.Create(test._save.Error, GeneratedJsonContext.Default.ErrorResponse),
                },
                ("POST", "/api/v1/Folders") => Json(
                    JsonContent.Create(
                        new CreateFolderResponse(Guid.NewGuid(), "Apps", null, null, 0),
                        GeneratedJsonContext.Default.CreateFolderResponse
                    )
                ),
                ("PUT", _) => Json(new StringContent("")),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            };
            return Task.FromResult(response);
        }

        private static HttpResponseMessage Json(HttpContent content) => new(HttpStatusCode.OK) { Content = content };
    }
}
