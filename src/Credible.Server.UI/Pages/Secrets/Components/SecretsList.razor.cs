using System.Net.Http.Json;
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
        public Guid? FolderUid { get; set; }

        protected override async Task OnParametersSetAsync()
        {
            if (FolderUid != _prevFolderId)
            {
                await _table.ReloadServerData();
                _prevFolderId = FolderUid;
            }

            await base.OnParametersSetAsync();
        }

        private async Task CreateAsync()
        {
            await ShowEditDialogAsync("Create secret", null);
            await _table.ReloadServerData();
        }

        private async Task EditAsync(Secret secret)
        {
            await ShowEditDialogAsync("Edit secret", secret.Uid);
            await _table.ReloadServerData();
        }

        private async Task<TableData<Secret>> GetDataAsync(TableState tableState)
        {
            var result = new TableData<Secret>
            {
                Items = Enumerable.Empty<Secret>()
            };

            if (FolderUid == null)
            {
                return result;
            }

            try
            {
                var request = new SecretListRequest(FolderUid.Value)
                {
                    PageIndex = tableState.Page,
                    PageSize = tableState.PageSize,
                    Filter = _searchValue
                };
                var response = await _httpClient.GetFromJsonAsync<ListResponse<SecretListItem>>("Secrets", request);

                if (response?.Items != null)
                {
                    result.Items = response.Items.Select(i => new Secret(FolderUid.Value) { Uid = i.Uid, Name = i.Name });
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

        private async Task ShowEditDialogAsync(string title, Guid? secretUid)
        {
            if (FolderUid == null)
            {
                return;
            }

            var parameters = new DialogParameters
            {
                { nameof(EditSecretDialog.SecretUid), secretUid },
                { nameof(EditSecretDialog.FolderUid), FolderUid.Value }
            };
            await _dialogService.Show<EditSecretDialog>(title, parameters).Result;
            await _table.ReloadServerData();
        }
    }
}
