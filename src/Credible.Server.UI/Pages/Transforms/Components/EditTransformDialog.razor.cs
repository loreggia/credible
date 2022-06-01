using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Transforms.Models;
using Credible.Shared.Models.Transforms;
using Microsoft.AspNetCore.Components;
using MudBlazor;

using TransformStep = Credible.Server.UI.Pages.Transforms.Models.TransformStep;

namespace Credible.Server.UI.Pages.Transforms.Components;

public partial class EditTransformDialog
{
    private TransformStep? _draggingStep;
    private bool _isLoading;

    private bool _isValid;
    private Transform? _transform;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public MudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    [Parameter, EditorRequired]
    public Guid? TransformUid { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadDataAsync();
    }

    private void Cancel() => MudDialog.Cancel();

    private void HandleDragEnd()
    {
        Console.WriteLine($"DragEnd: {_draggingStep?.Name}");
        _draggingStep = null;
    }

    private void HandleDragStart(TransformStep step)
    {
        Console.WriteLine($"DragStart: {step.Name}");
        _draggingStep = step;
    }

    private void HandleDrop(TransformStep targetStep, bool before)
    {
        if (_transform == null || _draggingStep == null)
        {
            return;
        }

        Console.WriteLine($"Drop: {_draggingStep.Name} on {targetStep.Name}");

        var targetOrder = before ? targetStep.Order : targetStep.Order + 1;
        _transform.Steps.Where(x => x.Order >= targetOrder).ToList().ForEach(x => x.Order++);
        _draggingStep.Order = targetOrder;

        var steps = _transform.Steps.OrderBy(x => x.Order).ToList();
        for (var i = 0; i < steps.Count; i++)
        {
            steps[i].Order = i;
            steps[i].IsDragOverTop = false;
            steps[i].IsDragOverBottom = false;
        }
    }

    private async Task LoadDataAsync()
    {
        if (TransformUid == null)
        {
            _transform = new Transform
            {
                Steps =
                {
                    new TransformStep(Guid.Empty, "Type 1", "Step 1"),
                    new TransformStep(Guid.Empty, "Type 2", "Step 2"),
                    new TransformStep(Guid.Empty, "Type 3", "Step 3"),
                }
            };
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            var response = await HttpClient.GetFromJsonAsync<GetTransformResponse>($"Transforms/{TransformUid}");
            if (response != null)
            {
                _transform = new Transform(
                    response.Uid,
                    response.Name,
                    response.Steps.Select(s => new TransformStep(s.Uid, s.Type, s.Name))
                );
            }
            else
            {
                Snackbar.Add("Failed to load transform.", Severity.Error);
                MudDialog.Cancel();
            }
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

    private async Task SubmitAsync()
    {
        if (_transform == null)
        {
            return;
        }

        _isLoading = true;
        StateHasChanged();

        try
        {
            HttpResponseMessage response;

            if (_transform.Uid == null)
            {
                var request = new CreateTransformRequest(_transform.Name!);
                response = await HttpClient.PostAsJsonAsync("Transforms", request);
            }
            else
            {
                var request = new UpdateTransformRequest(_transform.Uid.Value, _transform.Name!);
                response = await HttpClient.PutAsJsonAsync($"Transforms/{_transform.Uid}", request);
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
}
