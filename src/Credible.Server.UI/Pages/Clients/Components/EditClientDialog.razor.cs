using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Components;

public partial class EditClientDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private readonly NewClientKey _key = new();
    private ErrorResponse? _error;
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
        _error = null;

        _isLoading = true;

        try
        {
            HttpResponseMessage response;
            object? result = null;

            if (Client.Id == null)
            {
                var request = new CreateClientRequest(Client.Name!, _key.RequestValue);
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

            _error = await response.GetErrorResponseAsync();

            if (_error is null)
            {
                await Notifications.ShowSuccessAsync(CommonTexts.ChangesSaved);
                await Dialog.CloseAsync(DialogResult.Ok(result));
            }

            response.Dispose();
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
        finally
        {
            _isLoading = false;
        }
    }
}
