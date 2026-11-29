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
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private FluentDataGrid<Client> _grid = null!;
    private string? _appliedSearch;
    private string? _searchValue;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// The search to start with, e.g. from a search result.
    /// </summary>
    [SupplyParameterFromQuery(Name = "search")]
    public string? InitialSearch { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        // the query changes without a new page when a search result is opened from here
        if (InitialSearch == _appliedSearch)
        {
            return;
        }

        _appliedSearch = InitialSearch;
        _searchValue = InitialSearch;
        if (_grid != null)
        {
            await _pagination.SetCurrentPageIndexAsync(0);
            await _grid.RefreshDataAsync();
        }
    }

    private async ValueTask<GridItemsProviderResult<Client>> GetDataAsync(GridItemsProviderRequest<Client> request)
    {
        try
        {
            var listRequest = new ClientListRequest
            {
                Filter = _searchValue,
                PageIndex = request.GetPageIndex(),
                PageSize = request.GetPageSize(),
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<ClientListItem>>(
                "Clients",
                listRequest,
                request.CancellationToken
            );

            if (response != null)
            {
                return response
                    .Items.Select(i => new Client { Name = i.Name, Id = i.Id })
                    .ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<Client>();
    }

    private async Task OnAdd()
    {
        var client = new Client();
        var result = await ShowEditDialogAsync(client, "Create Client");
        if (result != null)
        {
            await ShowSecretDialogAsync(client.Name, result.Id, result.Secret);
        }
    }

    private async Task OnDelete(Client client)
    {
        var confirmed = await DialogService.ConfirmAsync(
            "Delete Client",
            $"Are you sure you want to delete the client {client.Name}?",
            "Delete"
        );

        if (confirmed)
        {
            using var response = await HttpClient.DeleteAsync($"Clients/{client.Id}");
            await Notifications.HandleResponseAsync(response);
            await _grid.RefreshDataAsync();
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

        var confirmed = await DialogService.ConfirmAsync(
            "Reset Secret",
            "Are you sure you want to reset the secret? Applications using the old secret will no longer be able to authenticate.",
            "Reset"
        );

        if (!confirmed)
        {
            return;
        }

        using var response = await HttpClient.PutAsync($"Clients/{client.Id}/ResetSecret", null);
        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync(
                GeneratedJsonContext.Default.ResetClientSecretResponse
            );
            await ShowSecretDialogAsync(client.Name, client.Id, result?.Secret ?? "Failed to fetch secret.");
        }
        else
        {
            await Notifications.HandleResponseAsync(response);
        }
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task<CreateClientResponse?> ShowEditDialogAsync(Client client, string title)
    {
        var result = await DialogService.ShowDialogAsync<EditClientDialog>(options =>
        {
            options.Header.Title = title;
            options.Parameters.Add(nameof(EditClientDialog.Client), client);
        });
        await _grid.RefreshDataAsync();
        return result.Cancelled ? null : result.Value as CreateClientResponse;
    }

    private async Task ShowSecretDialogAsync(string? name, string? clientId, string secret)
    {
        await DialogService.ShowDialogAsync<SecretDialog>(options =>
        {
            options.Header.Title = $"Secret of {name}";
            options.Parameters.Add(nameof(SecretDialog.ClientId), clientId);
            options.Parameters.Add(nameof(SecretDialog.Secret), secret);
        });
    }
}
