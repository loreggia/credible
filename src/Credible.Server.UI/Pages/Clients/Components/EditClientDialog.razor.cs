using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Components;

public partial class EditClientDialog
{
    private bool _isLoading;

    private bool _isValid;

    [Parameter, EditorRequired]
    public Client Client { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IMudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    private void Cancel() => MudDialog.Cancel();

    private async Task SubmitAsync()
    {
        _isLoading = true;

        try
        {
            HttpResponseMessage response;
            object? result = null;

            if (Client.Id == null)
            {
                var request = new CreateClientRequest(Client.Name!);
                response = await HttpClient.PostAsJsonAsync(
                    "Clients",
                    request,
                    GeneratedJsonContext.Default.CreateClientRequest
                );

                if (response.IsSuccessStatusCode)
                {
                    result = await response.Content.ReadFromJsonAsync(
                        GeneratedJsonContext.Default.CreateClientResponse
                    );
                }
            }
            else
            {
                var request = new UpdateClientRequest(Client.Id, Client.Name!);
                response = await HttpClient.PutAsJsonAsync(
                    $"Clients/{Client.Id}",
                    request,
                    GeneratedJsonContext.Default.UpdateClientRequest
                );
            }

            Snackbar.HandleResponse(response);

            if (response.IsSuccessStatusCode)
            {
                MudDialog.Close(result);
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
