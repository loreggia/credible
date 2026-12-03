using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Components;

public partial class ClientKeysDialog
{
    private ErrorResponse? _error;
    private bool _isLoading;
    private List<ClientKeyInfo> _keys = [];
    private NewClientKey _newKey = new();
    private string? _privateKey;

    [Parameter, EditorRequired]
    public Client Client { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    protected override void OnInitialized()
    {
        // once: the dialog provider sets the parameters again when another dialog (e.g. a confirmation) opens or closes
        _keys = Client.Keys.ToList();
    }

    private async Task AddAsync()
    {
        _error = null;
        _privateKey = null;
        _isLoading = true;

        try
        {
            using var response = await HttpClient.PostAsJsonAsync(
                $"Clients/{Client.Id}/Keys",
                new AddClientKeyRequest(Client.Id!, _newKey.RequestValue),
                GeneratedJsonContext.Default.AddClientKeyRequest
            );

            _error = await response.GetErrorResponseAsync();
            if (_error is null)
            {
                var result = await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ClientKeyResponse);
                if (result != null)
                {
                    _keys.Add(result.Key);
                    _privateKey = result.PrivateKey;
                }

                _newKey = new NewClientKey();
                await Notifications.ShowSuccessAsync("Key added.");
            }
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

    private async Task RemoveAsync(ClientKeyInfo key)
    {
        var confirmed = await DialogService.ConfirmAsync(
            "Remove Key",
            "Are you sure you want to remove the key? Applications using it will no longer be able to authenticate.",
            "Remove"
        );

        if (!confirmed)
        {
            return;
        }

        _error = null;
        _isLoading = true;

        try
        {
            using var response = await HttpClient.DeleteAsync(
                $"Clients/{Client.Id}/Keys/{Uri.EscapeDataString(key.Id)}"
            );

            _error = await response.GetErrorResponseAsync();
            if (_error is null)
            {
                _keys.Remove(key);
                await Notifications.ShowSuccessAsync("Key removed.");
            }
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
