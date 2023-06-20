using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models.Clients;
using Microsoft.AspNetCore.Components;
using MudBlazor;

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
    public MudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    private void Cancel() => MudDialog.Cancel();

    private async Task SubmitAsync()
    {
        _isLoading = true;
        StateHasChanged();

        try
        {
            HttpResponseMessage response;
            object? result = null;

            if (Client.Id == null)
            {
                var request = new CreateClientRequest(Client.Name!);
                response = await HttpClient.PostAsJsonAsync("Clients", request);

                if (response.IsSuccessStatusCode)
                {
                    result = await response.Content.ReadFromJsonAsync<CreateClientResponse>();
                }
            }
            else
            {
                var request = new UpdateClientRequest(Client.Id, Client.Name!);
                response = await HttpClient.PutAsJsonAsync($"Clients/{Client.Id}", request);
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
