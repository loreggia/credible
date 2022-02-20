using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;

namespace Credible.Server.UI.Pages.Secrets.Components
{
    public partial class EditSecretDialog
    {
        private bool _isLoading;
        private bool _isValid;
        private bool _valueInputDots = true;

        [Inject]
        public HttpClient HttpClient { get; set; } = null!;

        [CascadingParameter]
        public MudDialogInstance MudDialog { get; set; } = null!;

        [Parameter]
        public Secret Secret { get; set; } = null!;

        [Inject]
        public ISnackbar Snackbar { get; set; } = null!;

        private void Cancel()
        {
            MudDialog.Cancel();
        }

        private void ChangeValueInputType()
        {
            _valueInputDots = !_valueInputDots;
        }

        private void DeleteFile(SecretFile file)
        {
            Secret.Files.Remove(file);
        }

        private string GetDownloadLink(SecretFile file)
        {
            return file.Uid != null
                ? $"{HttpClient.BaseAddress}/Secrets/File/{file.Uid}"
                : string.Empty;
        }

        private async Task Submit()
        {
            try
            {
                _isLoading = true;
                StateHasChanged();

                HttpResponseMessage response;
                if (Secret.Uid == null)
                {
                    var request = new CreateSecretRequest(Secret.FolderUid, Secret.Name!, Secret.Value);
                    response = await HttpClient.PostAsJsonAsync("Secrets", request);
                }
                else
                {
                    var request = new UpdateSecretRequest(Secret.FolderUid, Secret.Name!, Secret.Value);
                    response = await HttpClient.PutAsJsonAsync($"Secrets/{Secret.Uid}", request);
                }

                Snackbar.HandleResponse(response);

                MudDialog.Close(DialogResult.Ok(true));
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

        private void UploadFiles(InputFileChangeEventArgs e)
        {
            var files = e.GetMultipleFiles()
                .Select(f => new SecretFile(f));
            Secret.Files.AddRange(files);
        }
    }
}
