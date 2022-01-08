using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Clients;

public partial class Clients
{
    private readonly Dictionary<string, object?> _editCache = new();
    private readonly List<Client> _items = new();
    private string? _searchValue;
    private Client? _selectedItem;
    private MudTable<Client> _table = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await GetData();
    }

    private async Task GetData()
    {
        try
        {
            var clients = await HttpClient.GetFromJsonAsync<ListResponse<ListItem>>("Clients");

            if (clients != null)
            {
                _items.Clear();
                _items.AddRange(clients.Items.Select(i => new Client
                {
                    Id = i.Id,
                    Name = i.Name,
                    ClientId = i.ClientId
                }));
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
    }

    private async Task OnAdd()
    {
        var client = new Client();
        _items.Insert(0, client);
        // TODO workaround for Mudblazor bug: https://github.com/MudBlazor/MudBlazor/issues/3279
        StateHasChanged();
        _table.SetSelectedItem(client);
        await Task.Delay(100);
        StateHasChanged();
        _table.SetEditingItem(client);
    }

    private async Task OnCommitEdit()
    {
        if (_selectedItem == null)
        {
            return;
        }

        HttpResponseMessage response;

        if (string.IsNullOrEmpty(_selectedItem.Id))
        {
            var request = new CreateRequest(_selectedItem.Name!);
            response = await HttpClient.PostAsJsonAsync("Clients", request);
        }
        else
        {
            var request = new UpdateRequest(_selectedItem.Id!, _selectedItem.Name!);
            response = await HttpClient.PutAsJsonAsync($"Clients/{_selectedItem.Id}", request);
        }

        Snackbar.HandleResponse(response);
        await GetData();
    }

    private async Task OnDelete(Client client)
    {
        var response = await HttpClient.DeleteAsync($"Clients/{client.Id}");
        Snackbar.HandleResponse(response);
        await GetData();
    }

    private bool OnFilter(Client item)
    {
        return string.IsNullOrEmpty(_searchValue) ||
               item.Name?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true ||
               item.ClientId?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true;
    }

    private void OnRowEditCancel(object obj)
    {
        if (obj is Client client)
        {
            if (string.IsNullOrEmpty(client.Id))
            {
                _items.Remove(client);
            }
            else
            {
                obj.SetPropertyValues(_editCache);
            }
            StateHasChanged();
        }
    }

    private void OnRowEditPreview(object obj)
    {
        obj.GetPropertyValues(_editCache);
    }
}
