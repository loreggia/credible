using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Secrets;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class EditSecretDialog : IAsyncDisposable
{
    private List<EnvironmentListItem> _environments = [];
    private Guid? _newOverrideEnvironment;
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private string? _baseAddress;
    private IJSObjectReference? _fileDownloadModule;
    private ErrorResponse? _error;
    private HistoryView? _history;
    private bool _isLoading;
    private Secret? _secret;

    [Parameter, Required]
    public Guid FolderUid { get; set; }

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    /// <summary>
    /// What a new secret holds; an existing secret keeps its kind.
    /// </summary>
    [Parameter]
    public SecretKind Kind { get; set; }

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
            _error = ex.ToErrorResponse();
            StateHasChanged();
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

    /// <summary>
    /// Shows the form again. Changes that weren't saved are kept, unless a version was restored.
    /// </summary>
    private void CloseHistory()
    {
        _error = null;
        _history = null;
    }

    private void OpenHistory(string? environment, string subject)
    {
        _error = null;
        _history = new HistoryView(environment, subject);
    }

    /// <summary>
    /// Downloads a version of a file with a one-time token.
    /// </summary>
    private async Task DownloadVersionAsync(SecretVersionListItem version)
    {
        if (_fileDownloadModule == null)
        {
            _error = new ErrorResponse("File download is not available.");
            return;
        }

        if (_secret?.Uid is not { } uid)
        {
            return;
        }

        try
        {
            var ott = await HttpClient.GetOneTimeTokenAsync();
            var fileUrl = SecretFileUrls.Get(_baseAddress, uid, _history?.Environment, ott, version.Version);
            await _fileDownloadModule.InvokeVoidAsync("triggerFileDownload", fileUrl, version.File?.FileName ?? "file");
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
    }

    /// <summary>
    /// A restored version is saved, so the form shows the saved values again.
    /// </summary>
    private async Task RestoredAsync(int version)
    {
        await LoadDataAsync();
    }

    private void ShowError(ErrorResponse error) => _error = error;

    /// <summary>
    /// Downloads a saved file with a one-time token, so the browser downloads it directly.
    /// </summary>
    /// <param name="environment">The environment whose file is downloaded, or null for the default.</param>
    /// <param name="file">The file.</param>
    private async Task DownloadFile(string? environment, SecretFileValue file)
    {
        if (_fileDownloadModule == null)
        {
            _error = new ErrorResponse("File download is not available.");
            return;
        }

        if (_secret?.Uid is not { } uid)
        {
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            var ott = await HttpClient.GetOneTimeTokenAsync();
            var fileUrl = SecretFileUrls.Get(_baseAddress, uid, environment, ott);
            await _fileDownloadModule.InvokeVoidAsync("triggerFileDownload", fileUrl, file.FileName);
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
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
            _secret = new Secret(FolderUid, Kind);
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
                _secret = new Secret(response.FolderUid, response.Kind)
                {
                    Uid = response.Uid,
                    Name = response.Name,
                    Value = response.Value,
                    Version = response.Version,
                    Revocation = response.Revocation,
                };
                _secret.File.Saved = response.File;
                _secret.Expiry.Load(response.Expiry);
                foreach (var o in response.Overrides)
                {
                    var secretOverride = new SecretOverride(o.EnvironmentUid, o.EnvironmentName, o.Value)
                    {
                        Version = o.Version,
                        Revocation = o.Revocation,
                    };
                    secretOverride.File.Saved = o.File;
                    secretOverride.Expiry.Load(o.Expiry);
                    _secret.Overrides.Add(secretOverride);
                }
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
            _error = ex.ToErrorResponse();
        }
    }

    private void RemoveOverride(SecretOverride secretOverride)
    {
        _secret?.Overrides.Remove(secretOverride);
    }

    private async Task Submit()
    {
        _error = null;

        if (_secret == null)
        {
            return;
        }

        try
        {
            _isLoading = true;

            HttpResponseMessage response;
            using var content = new MultipartFormDataContent();

            var isFile = _secret.Kind == SecretKind.File;
            if (isFile)
            {
                // the new files, each in a part named after its environment (or the default)
                AddUpload(content, SecretFileParts.Default, _secret.File);
                foreach (var o in _secret.Overrides)
                {
                    AddUpload(content, SecretFileParts.ForEnvironment(o.EnvironmentUid), o.File);
                }
            }

            var overrides = _secret
                .Overrides.Select(o => new SecretValueOverride(
                    o.EnvironmentUid,
                    isFile ? null : o.Value ?? "",
                    o.Expiry.ToExpiresAt()
                ))
                .ToList();
            var value = isFile ? null : _secret.Value;

            if (_secret.Uid == null)
            {
                var request = new CreateSecretRequest(_secret.FolderUid, _secret.Name!, value, overrides, _secret.Kind)
                {
                    ExpiresAt = _secret.Expiry.ToExpiresAt(),
                };
                content.Add(JsonContent.Create(request, GeneratedJsonContext.Default.CreateSecretRequest), "request");
                response = await HttpClient.PostAsync("Secrets", content);
            }
            else
            {
                var request = new UpdateSecretRequest(_secret.Uid.Value, _secret.Name!, value, overrides)
                {
                    ExpiresAt = _secret.Expiry.ToExpiresAt(),
                };
                content.Add(JsonContent.Create(request, GeneratedJsonContext.Default.UpdateSecretRequest), "request");
                response = await HttpClient.PutAsync($"Secrets/{_secret.Uid}", content);
            }

            _error = await response.GetErrorResponseAsync();

            if (_error is null)
            {
                await Notifications.ShowSuccessAsync("Changes saved.");
                await Dialog.CloseAsync();
            }

            response.Dispose();
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private static void AddUpload(MultipartFormDataContent content, string part, SecretFileValue file)
    {
        if (file.Upload is not { } upload)
        {
            return;
        }

        var fileContent = new ByteArrayContent(upload.Content)
        {
            Headers = { ContentType = new MediaTypeHeaderValue(upload.ContentType) },
        };
        content.Add(fileContent, part, upload.Name);
    }

    /// <summary>
    /// The history the drawer shows instead of the form.
    /// </summary>
    /// <param name="Environment">The environment whose override's versions are shown, or null for the default's.</param>
    /// <param name="Subject">What the versions are of.</param>
    private sealed record HistoryView(string? Environment, string Subject);
}
