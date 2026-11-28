using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using SecretFile = Credible.Server.UI.Pages.Secrets.Models.SecretFile;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class EditSecretDialog : IAsyncDisposable
{
    private readonly List<Guid> _deletedFiles = [];
    private List<EnvironmentListItem> _environments = [];
    private Guid? _newOverrideEnvironment;
    private readonly string _fileInputId = $"file-input-{Guid.NewGuid():N}";
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private string? _baseAddress;
    private IJSObjectReference? _fileDownloadModule;
    private bool _isLoading;
    private Secret? _secret;
    private bool _valueInputDots = true;

    [Parameter, Required]
    public Guid FolderUid { get; set; }

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Parameter]
    public Guid? SecretUid { get; set; }

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// The environments that don't have an override yet.
    /// </summary>
    private List<EnvironmentListItem> AvailableEnvironments =>
        _environments.Where(e => _secret?.Overrides.All(o => o.EnvironmentUid != e.Uid) == true).ToList();

    public async ValueTask DisposeAsync()
    {
        if (_fileDownloadModule != null)
        {
            await _fileDownloadModule.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _fileDownloadModule = await JsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/FileDownload.js");
        }
        catch (JSException ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    protected override async Task OnInitializedAsync()
    {
        await Task.WhenAll(LoadDataAsync(), LoadEnvironmentsAsync());
        _baseAddress = HttpClient.BaseAddress?.ToString().TrimEnd('/');
    }

    private void AddOverride()
    {
        if (
            _secret == null
            || _environments.Find(e => e.Uid == _newOverrideEnvironment) is not { } environment
            || _secret.Overrides.Exists(o => o.EnvironmentUid == environment.Uid)
        )
        {
            return;
        }

        // keep the environments' order
        _secret.Overrides.Add(new SecretOverride(environment.Uid, environment.Name, ""));
        _secret.Overrides.Sort(
            (a, b) =>
                _environments.FindIndex(e => e.Uid == a.EnvironmentUid)
                - _environments.FindIndex(e => e.Uid == b.EnvironmentUid)
        );
        _newOverrideEnvironment = null;
    }

    private Task CancelAsync() => Dialog.CancelAsync();

    private void ChangeValueInputType()
    {
        _valueInputDots = !_valueInputDots;
    }

    private void DeleteFile(SecretFile file)
    {
        if (_secret == null)
        {
            return;
        }

        _secret.Files.Remove(file);
        if (file.Uid != null)
        {
            _deletedFiles.Add(file.Uid.Value);
        }
    }

    private async Task DownloadFile(SecretFile file)
    {
        if (_fileDownloadModule == null)
        {
            await Notifications.ShowErrorAsync("File download is not available.");
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            var ott = await HttpClient.GetOneTimeTokenAsync();
            var fileUrl = $"{_baseAddress}/Secrets/File/{file.Uid}?ott={ott}";
            await _fileDownloadModule.InvokeVoidAsync("triggerFileDownload", fileUrl, file.Name);
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task LoadDataAsync()
    {
        if (SecretUid == null)
        {
            _secret = new Secret(FolderUid);
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            var response = await HttpClient.GetFromJsonAsync(
                $"Secrets/{SecretUid}",
                GeneratedJsonContext.Default.GetSecretResponse
            );
            if (response != null)
            {
                _secret = new Secret(
                    response.Uid,
                    response.FolderUid,
                    response.Name,
                    response.Value,
                    response.Files.Select(x => new SecretFile(x.Uid, x.Name, x.ContentType, x.UploadDate))
                );
                _secret.Overrides.AddRange(
                    (response.Overrides ?? []).Select(o => new SecretOverride(
                        o.EnvironmentUid,
                        o.EnvironmentName,
                        o.Value
                    ))
                );
            }
            else
            {
                await Notifications.ShowErrorAsync("Failed to load secret.");
                await Dialog.CancelAsync();
            }
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
            await Dialog.CancelAsync();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async Task LoadEnvironmentsAsync()
    {
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Environments",
                GeneratedJsonContext.Default.ListResponseEnvironmentListItem
            );
            _environments = response?.Items.ToList() ?? [];
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private void RemoveOverride(SecretOverride secretOverride)
    {
        _secret?.Overrides.Remove(secretOverride);
    }

    private async Task Submit()
    {
        if (_secret == null)
        {
            return;
        }

        try
        {
            _isLoading = true;

            HttpResponseMessage response;
            using var content = new MultipartFormDataContent();

            foreach (var file in _secret.Files.Where(f => f.FileUpload != null))
            {
                var fileContent = new StreamContent(file.FileUpload!.OpenReadStream(1024 * 1024 * 5))
                {
                    Headers = { ContentType = new MediaTypeHeaderValue(file.ContentType) },
                };
                content.Add(fileContent, nameof(CreateSecretRequest.Files), file.Name);
            }

            var overrides = _secret
                .Overrides.Select(o => new SecretValueOverride(o.EnvironmentUid, o.Value ?? ""))
                .ToList();

            if (_secret.Uid == null)
            {
                var request = new CreateSecretRequest(_secret.FolderUid, _secret.Name!, _secret.Value, overrides);
                content.Add(JsonContent.Create(request, GeneratedJsonContext.Default.CreateSecretRequest), "request");
                response = await HttpClient.PostAsync("Secrets", content);
            }
            else
            {
                var request = new UpdateSecretRequest(
                    _secret.Uid.Value,
                    _secret.Name!,
                    _secret.Value,
                    _deletedFiles,
                    overrides
                );
                content.Add(JsonContent.Create(request, GeneratedJsonContext.Default.UpdateSecretRequest), "request");
                response = await HttpClient.PutAsync($"Secrets/{_secret.Uid}", content);
            }

            await Notifications.HandleResponseAsync(response);

            if (response.IsSuccessStatusCode)
            {
                await Dialog.CloseAsync();
            }

            response.Dispose();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void UploadFiles(InputFileChangeEventArgs e)
    {
        if (_secret == null)
        {
            return;
        }

        var files = e.GetMultipleFiles().Select(f => new SecretFile(f));
        _secret.Files.AddRange(files);
    }
}
