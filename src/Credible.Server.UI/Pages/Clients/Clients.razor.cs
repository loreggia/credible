using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Components;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Clients;

public partial class Clients
{
    private string? _searchValue;
    private MudTable<Client> _table = null!;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    private async Task<TableData<Client>> GetDataAsync(TableState state, CancellationToken ct)
    {
        var result = new TableData<Client>();

        try
        {
            var request = new ClientListRequest
            {
                Filter = _searchValue,
                PageIndex = state.Page,
                PageSize = state.PageSize,
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<ClientListItem>>("Clients", request, ct);

            if (response != null)
            {
                result.TotalItems = (int)response.TotalCount;
                result.Items = response.Items.Select(i => new Client { Name = i.Name, Id = i.Id });
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }

        return result;
    }

    private async Task OnAdd()
    {
        var client = new Client();
        var result = await ShowEditDialogAsync(client, "Create Client");
        if (result != null)
        {
            await ShowSecretDialogAsync(client, result.Secret);
        }
    }

    private async Task OnDelete(Client client)
    {
        //var response = await HttpClient.DeleteAsync($"Clients/{client.Id}");
        var confirmation = await DialogService.ShowMessageBoxAsync(
            "Confirm Delete",
            $"Are you sure you want to delete the client {client.Name}?",
            cancelText: "Cancel"
        );

        if (confirmation == true)
        {
            using var response = await HttpClient.DeleteAsync($"Clients/{client.Id}");
            Snackbar.HandleResponse(response);
            await _table.ReloadServerData();
        }
    }

    private async Task OnEdit(Client client)
    {
        await ShowEditDialogAsync(client, "Edit Client");
    }

    private async Task OnResetSecret(Client client)
    {
        if (client.Id == null)
        {
            return;
        }

        var confirmation = await DialogService.ShowMessageBoxAsync(
            "Confirmation",
            "Are you sure you want to reset the secret? Applications using the old secret will no longer be able to authenticate.",
            cancelText: "Cancel"
        );

        if (confirmation != true)
        {
            return;
        }

        using var response = await HttpClient.PutAsync($"Clients/{client.Id}/ResetSecret", null);
        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync(
                GeneratedJsonContext.Default.ResetClientSecretResponse
            );
            await ShowSecretDialogAsync(client, result?.Secret ?? "Failed to fetch secret.");
        }
        else
        {
            Snackbar.HandleResponse(response);
        }
    }

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private async Task<CreateClientResponse?> ShowEditDialogAsync(Client client, string title)
    {
        var parameters = new DialogParameters { { nameof(EditClientDialog.Client), client } };
        var dialog = await DialogService.ShowAsync<EditClientDialog>(title, parameters);
        var dialogResult = await dialog.GetReturnValueAsync<CreateClientResponse?>();
        await _table.ReloadServerData();
        return dialogResult;
    }

    private async Task ShowSecretDialogAsync(Client client, string secret)
    {
        var parameters = new DialogParameters
        {
            { nameof(SecretDialog.ClientId), client.Id },
            { nameof(SecretDialog.Secret), secret },
        };
        var dialog = await DialogService.ShowAsync<SecretDialog>("Client Application Secret", parameters);
        await dialog.Result;
    }
}
