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

    private async Task LoadDataAsync()
    {
        if (TransformUid == null)
        {
            _transform = new Transform();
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
                    response.Steps.Select(x => new TransformStep(x.Uid, x.Type, x.Name))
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
