using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Secrets.Components
{
    public partial class SecretsList
    {
        private Guid? _prevFolderId;
        private string? _searchValue;
        private MudTable<Secret> _table = null!;

        [Parameter]
        public Guid? FolderId { get; set; }

        protected override async Task OnParametersSetAsync()
        {
            if (FolderId != _prevFolderId)
            {
                await _table.ReloadServerData();
                _prevFolderId = FolderId;
            }

            await base.OnParametersSetAsync();
        }

        private async Task CreateAsync()
        {
            await ShowEditDialogAsync("Create secret", new Secret());
            await _table.ReloadServerData();
        }

        private async Task EditAsync(Secret secret)
        {
            await ShowEditDialogAsync("Edit secret", secret);
            await _table.ReloadServerData();
        }

        private async Task<TableData<Secret>> GetDataAsync(TableState tableState)
        {
            var result = new TableData<Secret>
            {
                Items = Enumerable.Empty<Secret>()
            };

            if (FolderId == null)
            {
                return result;
            }

            try
            {
                var request = new SecretListRequest(FolderId.Value, tableState.Page, tableState.PageSize, _searchValue);
                var response = await _httpClient.GetFromJsonAsync<ListResponse<SecretListItem>>("Secrets", request);

                if (response?.Items != null)
                {
                    result.Items = response.Items.Select(i => new Secret { Uid = i.Uid, Name = i.Name });
                    result.TotalItems = (int)response.TotalCount;
                }
            }
            catch (AccessTokenNotAvailableException ex)
            {
                ex.Redirect();
            }

            return result;
        }

        private async Task SearchValueChangedAsync(string value)
        {
            _searchValue = value;
            await _table.ReloadServerData();
        }

        private async Task ShowEditDialogAsync(string title, Secret secret)
        {
            var parameters = new DialogParameters { { nameof(EditSecretDialog.Secret), secret } };
            var dialog = _dialogService.Show<EditSecretDialog>(title, parameters);
            var result = await dialog.Result;

            if (result.Cancelled)
            {
                return;
            }

            HttpResponseMessage response;

            if (secret.Uid == null)
            {
                var request = new CreateSecretRequest(FolderId!.Value, secret.Name!, secret.Value);
                response = await _httpClient.PostAsJsonAsync("Secrets", request);
            }
            else
            {
                var request = new UpdateSecretRequest(secret.Uid.Value, secret.Name!, secret.Value);
                response = await _httpClient.PutAsJsonAsync($"Secrets/{secret.Uid}", request);
            }

            _snackbar.HandleResponse(response);
        }
    }
}
