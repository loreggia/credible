using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Components;

public partial class EditClientDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private bool _isLoading;

    [Parameter, EditorRequired]
    public Client Client { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    private Task CancelAsync() => Dialog.CancelAsync();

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

            await Notifications.HandleResponseAsync(response);

            if (response.IsSuccessStatusCode)
            {
                await Dialog.CloseAsync(DialogResult.Ok(result));
            }

            response.Dispose();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            _isLoading = false;
        }
    }
}
