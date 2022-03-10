using Credible.Server.UI.Extensions;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Credible.Server.UI.Pages.Transforms.Components;

public partial class EditTransformDialog
{
    private bool _isLoading;

    private bool _isValid;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public MudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    protected override void OnInitialized()
    {
        base.OnInitialized();
    }

    private void Cancel() => MudDialog.Cancel();

    private async Task SubmitAsync()
    {
        try
        {
            _isLoading = true;
            StateHasChanged();

            HttpResponseMessage response = null;

            Snackbar.HandleResponse(response);

            MudDialog.Close();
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
