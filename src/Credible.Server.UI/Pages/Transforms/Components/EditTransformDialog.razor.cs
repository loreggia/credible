using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Transforms.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using TransformStep = Credible.Server.UI.Pages.Transforms.Models.TransformStep;

namespace Credible.Server.UI.Pages.Transforms.Components;

public partial class EditTransformDialog
{
    private TransformStep? _draggingStep;
    private List<TransformHandlerListItem>? _handlers;
    private bool _isLoading;
    private bool _isValid = true;
    private string? _previewError;
    private string? _previewInput;
    private string? _previewOutput;
    private Transform? _transform;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IMudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    [Parameter, EditorRequired]
    public Guid? TransformUid { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadDataAsync();
    }

    private void Cancel() => MudDialog.Cancel();

    private void HandleAddStep()
    {
        if (_transform != null)
        {
            var order = _transform.Steps.Count;
            _transform.Steps.Add(new TransformStep { Name = $"Step {order + 1}", Order = order });
        }
    }

    private void HandleDrop(TransformStep targetStep, bool before)
    {
        if (_transform == null || _draggingStep == null)
        {
            return;
        }

        var targetOrder = before ? targetStep.Order : targetStep.Order + 1;
        _transform.Steps.Where(x => x.Order >= targetOrder).ToList().ForEach(x => x.Order++);
        _draggingStep.Order = targetOrder;

        var steps = _transform.Steps.OrderBy(x => x.Order).ToList();
        for (var i = 0; i < steps.Count; i++)
        {
            steps[i].Order = i;
        }
    }

    private void HandleRemoveStep(TransformStep step)
    {
        if (_transform != null)
        {
            _transform.Steps.Remove(step);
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
            Snackbar.HandleException(ex);
            MudDialog.Cancel();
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
            Snackbar.Add("Failed to load transform types.", Severity.Error);
            MudDialog.Cancel();
        }
    }

    private async Task LoadTransformAsync()
    {
        if (TransformUid == null)
        {
            _transform = new Transform();
            return;
        }

        var response = await HttpClient.GetFromJsonAsync(
            $"Transforms/{TransformUid}",
            GeneratedJsonContext.Default.GetTransformResponse
        );
        if (response != null)
        {
            _transform = new Transform(
                response.Uid,
                response.Name,
                response.Steps.Select(s => new TransformStep(s.Uid, s.Type, s.Name, s.Options))
            );
        }
        else
        {
            Snackbar.Add("Failed to load transform.", Severity.Error);
            MudDialog.Cancel();
        }
    }

    private async Task SubmitAsync()
    {
        if (_transform == null)
        {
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
                var request = new CreateTransformRequest(_transform.Name!, steps);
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

            Snackbar.HandleResponse(response);

            if (response.IsSuccessStatusCode)
            {
                MudDialog.Close();
            }

            response.Dispose();
        }
        catch (Exception ex)
        {
            Snackbar.HandleException(ex);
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
            var request = new ExecuteTransformPreviewRequest(_previewInput ?? "", steps);
            var httpResponse = await HttpClient.PostAsJsonAsync(
                "Transforms/ExecutePreview",
                request,
                GeneratedJsonContext.Default.ExecuteTransformPreviewRequest
            );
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
            Snackbar.HandleException(ex);
        }
    }
}
