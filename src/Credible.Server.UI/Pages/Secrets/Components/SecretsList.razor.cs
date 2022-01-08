using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Secrets.Components
{
    public partial class SecretsList
    {
        private readonly List<Secret> _items = new();
        private Guid? _previousFolderId;
        private string? _searchValue;

        [Parameter]
        public Guid? FolderId { get; set; }

        protected override async Task OnInitializedAsync()
        {
            await GetDataAsync();
        }

        protected override async Task OnParametersSetAsync()
        {
            if (FolderId != _previousFolderId)
            {
                await GetDataAsync();
                _previousFolderId = FolderId;
            }

            await base.OnParametersSetAsync();
        }

        private async Task CreateAsync()
        {
            await ShowEditDialogAsync("Create secret", new Secret());
            await GetDataAsync();
        }

        private async Task EditAsync(Secret secret)
        {
            await ShowEditDialogAsync("Edit secret", secret);
            await GetDataAsync();
        }

        private bool Filter(Secret item)
        {
            return string.IsNullOrEmpty(_searchValue) ||
                   item.Name?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true ||
                   item.Uid?.ToString().Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true;
        }

        private async Task GetDataAsync()
        {
            _items.Clear();

            if (FolderId == null)
            {
                return;
            }

            try
            {
                var request = new ListRequest<ListItem>();
                var response = await _httpClient.GetFromJsonAsync<ListResponse<ListItem>>($"Secrets/{FolderId}", request);

                if (response?.Items != null)
                {
                    _items.AddRange(response.Items.Select(i => new Secret
                    {
                        Uid = i.Uid,
                        Name = i.Name
                    }));
                }
            }
            catch (AccessTokenNotAvailableException ex)
            {
                ex.Redirect();
            }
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
                var request = new CreateRequest(secret.Name!, secret.Value);
                response = await _httpClient.PostAsJsonAsync("Folders", request);
            }
            else
            {
                var request = new UpdateRequest(secret.Uid.Value, secret.Name!, secret.Value);
                response = await _httpClient.PutAsJsonAsync($"Secrets/{secret.Uid}", request);
            }

            _snackbar.HandleResponse(response);
        }
    }
}
