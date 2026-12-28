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
            var response = await HttpClient.GetFromJsonAsync(
                "Clients",
                listRequest,
                GeneratedJsonContext.Default.ListResponseClientListItem,
                request.CancellationToken
            );

            if (response != null)
            {
                return response
                    .Items.Select(i => new Client
                    {
                        Name = i.Name,
                        Id = i.Id,
                        Keys = i.Keys,
                        FederatedCredentialCount = i.FederatedCredentialCount,
                    })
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
        var result = await ShowEditDialogAsync(client, ClientsTexts.Create);
        if (result?.PrivateKey != null)
        {
            await ShowPrivateKeyDialogAsync(result.Name, result.Id, result.PrivateKey);
        }
    }

    private async Task OnDelete(Client client)
    {
        var confirmed = await DialogService.ConfirmAsync(
            ClientsTexts.Delete,
            string.Format(CultureInfo.CurrentCulture, ClientsTexts.DeleteQuestion, client.Name),
            CommonTexts.Delete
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
        await ShowEditDialogAsync(client, ClientsTexts.Edit);
    }

    private async Task OnManageKeys(Client client)
    {
        await DialogService.ShowPanelAsync<ClientKeysDialog>(
            string.Format(CultureInfo.CurrentCulture, ClientsTexts.KeysOf, client.Name),
            options =>
            {
                options.Parameters.Add(nameof(ClientKeysDialog.Client), client);
            }
        );
        await _grid.RefreshDataAsync();
    }

    private async Task OnManageFederatedCredentials(Client client)
    {
        await DialogService.ShowPanelAsync<FederatedCredentialsDialog>(
            string.Format(CultureInfo.CurrentCulture, ClientsTexts.FederatedCredentialsOf, client.Name),
            options =>
            {
                options.Parameters.Add(nameof(FederatedCredentialsDialog.Client), client);
            }
        );
        await _grid.RefreshDataAsync();
    }

    private async Task OnRegenerateKey(Client client)
    {
        if (client.Id == null)
        {
            return;
        }

        var confirmed = await DialogService.ConfirmAsync(
            ClientsTexts.RegenerateKey,
            ClientsTexts.RegenerateKeyQuestion,
            ClientsTexts.Regenerate
        );

        if (!confirmed)
        {
            return;
        }

        using var response = await HttpClient.PutAsync($"Clients/{client.Id}/RegenerateKey", null);
        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ClientKeyResponse);
            await _grid.RefreshDataAsync();
            await ShowPrivateKeyDialogAsync(
                client.Name,
                client.Id,
                result?.PrivateKey ?? ClientsTexts.PrivateKeyFailed
            );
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
        var result = await DialogService.ShowPanelAsync<EditClientDialog>(title, options =>
        {
            options.Parameters.Add(nameof(EditClientDialog.Client), client);
        });
        await _grid.RefreshDataAsync();
        return result.Cancelled ? null : result.Value as CreateClientResponse;
    }

    private async Task ShowPrivateKeyDialogAsync(string? name, string? clientId, string privateKey)
    {
        await DialogService.ShowDialogAsync<PrivateKeyDialog>(options =>
        {
            options.SetTitle(string.Format(CultureInfo.CurrentCulture, ClientsTexts.PrivateKeyOf, name));
            options.Parameters.Add(nameof(PrivateKeyDialog.ClientId), clientId);
            options.Parameters.Add(nameof(PrivateKeyDialog.PrivateKey), privateKey);
        });
    }

    private static string KeysText(Client client)
    {
        var algorithms = string.Join(", ", client.Keys.Select(k => k.Algorithm).Distinct());
        return client.Keys.Count switch
        {
            0 => ClientsTexts.KeysNone,
            1 => string.Format(CultureInfo.CurrentCulture, ClientsTexts.KeysOne, algorithms),
            var count => string.Format(CultureInfo.CurrentCulture, ClientsTexts.KeysMany, count, algorithms),
        };
    }
}
