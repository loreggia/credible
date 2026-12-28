using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Transforms.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using TransformStep = Credible.Server.UI.Pages.Transforms.Models.TransformStep;

namespace Credible.Server.UI.Pages.Transforms.Components;

public partial class EditTransformDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private List<TransformHandlerListItem>? _handlers;
    private ErrorResponse? _error;
    private Guid? _folderUid;
    private bool _isLoading;
    private Guid? _previewEnvironmentUid;
    private string? _previewError;
    private string? _previewInput;
    private string? _previewOutput;
    private bool _previewReplaceSecrets;
    private Transform? _transform;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// The folder a new transform is created in; an existing transform stays in its own folder.
    /// </summary>
    [Parameter]
    public Guid? FolderUid { get; set; }

    /// <summary>
    /// Shows the transform without changing it, for users with only Read permission on its folder. The preview still
    /// works.
    /// </summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    [Parameter, EditorRequired]
    public Guid? TransformUid { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadDataAsync();
    }

    private Task CancelAsync() => Dialog.CancelAsync();

    private void HandleAddStep()
    {
        if (_transform != null)
        {
            var order = _transform.Steps.Count;
            _transform.Steps.Add(
                new TransformStep
                {
                    Name = string.Format(CultureInfo.CurrentCulture, TransformsTexts.StepName, order + 1),
                    Order = order,
                }
            );
        }
    }

    private void OnStepsReordered(IEnumerable<TransformStep>? steps)
    {
        if (steps == null)
        {
            return;
        }

        var order = 0;
        foreach (var step in steps)
        {
            step.Order = order++;
        }
    }

    private void HandleRemoveStep(TransformStep step)
    {
        if (_transform != null)
        {
            _transform.Steps.Remove(step);
            OnStepsReordered(_transform.Steps.OrderBy(s => s.Order).ToList());
        }
    }

    private async Task LoadDataAsync()
    {
        try
        {
            _isLoading = true;
            StateHasChanged();
            await LoadHandlersAsync();
            await LoadTransformAsync();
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

    private async Task LoadHandlersAsync()
    {
        var response = await HttpClient.GetFromJsonAsync(
            "Transforms/Handlers",
            GeneratedJsonContext.Default.ListResponseTransformHandlerListItem
        );
        if (response?.Items != null)
        {
            _handlers = response.Items.ToList();
        }
        else
        {
            await Notifications.ShowErrorAsync(TransformsTexts.TypesFailed);
            await Dialog.CancelAsync();
        }
    }

    private async Task LoadTransformAsync()
    {
        if (TransformUid == null)
        {
            _folderUid = FolderUid;
            _transform = new Transform();
            return;
        }

        var response = await HttpClient.GetFromJsonAsync(
            $"Transforms/{TransformUid}",
            GeneratedJsonContext.Default.GetTransformResponse
        );
        if (response != null)
        {
            _folderUid = response.FolderUid;
            _transform = new Transform(
                response.Uid,
                response.Name,
                response.Steps.Select(s => new TransformStep(s.Uid, s.Type, s.Name, s.Options))
            );
        }
        else
        {
            await Notifications.ShowErrorAsync(TransformsTexts.LoadFailed);
            await Dialog.CancelAsync();
        }
    }

    private async Task SubmitAsync()
    {
        _error = null;

        if (_transform == null)
        {
            return;
        }

        if (_transform.Uid == null && _folderUid == null)
        {
            _error = new ErrorResponse(TransformsTexts.FolderMissing);
            return;
        }

        _isLoading = true;

        try
        {
            HttpResponseMessage response;

            if (_transform.Uid == null)
            {
                var steps = _transform
                    .Steps.OrderBy(s => s.Order)
                    .Select(s => new CreateTransformRequest.TransformStep(
                        s.Name!,
                        s.Type!,
                        s.Options.ToDictionary(x => x.Key, x => x.Value)
                    ));
                var request = new CreateTransformRequest(_folderUid!.Value, _transform.Name!, steps);
                response = await HttpClient.PostAsJsonAsync(
                    "Transforms",
                    request,
                    GeneratedJsonContext.Default.CreateTransformRequest
                );
            }
            else
            {
                var steps = _transform
                    .Steps.OrderBy(s => s.Order)
                    .Select(s => new UpdateTransformRequest.TransformStep(
                        s.Uid,
                        s.Name!,
                        s.Type!,
                        s.Options.ToDictionary(x => x.Key, x => x.Value)
                    ));
                var request = new UpdateTransformRequest(_transform.Uid.Value, _transform.Name!, steps);
                response = await HttpClient.PutAsJsonAsync(
                    $"Transforms/{_transform.Uid}",
                    request,
                    GeneratedJsonContext.Default.UpdateTransformRequest
                );
            }

            _error = await response.GetErrorResponseAsync();

            if (_error is null)
            {
                await Notifications.ShowSuccessAsync(CommonTexts.ChangesSaved);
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

    private async Task UpdatePreviewAsync()
    {
        if (_transform == null)
        {
            return;
        }

        try
        {
            var steps = _transform
                .Steps.Where(s => !string.IsNullOrEmpty(s.Type))
                .OrderBy(s => s.Order)
                .Select(s => new ExecuteTransformPreviewRequest.TransformPreviewStep(
                    s.Type!,
                    s.Options.ToDictionary(x => x.Key, x => x.Value)
                ));
            var request = new ExecuteTransformPreviewRequest(_previewInput ?? "", steps)
            {
                ReplaceSecrets = _previewReplaceSecrets,
                EnvironmentUid = _previewEnvironmentUid,
                FolderUid = _folderUid,
            };
            using var httpResponse = await HttpClient.PostAsJsonAsync(
                "Transforms/ExecutePreview",
                request,
                GeneratedJsonContext.Default.ExecuteTransformPreviewRequest
            );
            if (await httpResponse.GetErrorResponseAsync() is { } error)
            {
                _previewError = error.Message;
                _previewOutput = null;
                return;
            }

            var response = await httpResponse.Content.ReadFromJsonAsync(
                GeneratedJsonContext.Default.ExecuteTransformResponse
            );
            if (response?.Success == true)
            {
                _previewOutput = response.Output;
                _previewError = null;
            }
            else
            {
                _previewError = response?.Output;
                _previewOutput = null;
            }
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
    }
}
