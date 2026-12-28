using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Components;

public partial class FederatedCredentialsDialog
{
    private List<FederatedCredentialInfo> _credentials = [];
    private ErrorResponse? _error;
    private bool _isLoading;
    private FederationSettings? _settings;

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

    protected override async Task OnInitializedAsync()
    {
        // once: the dialog provider sets the parameters again when another dialog opens or closes
        _isLoading = true;

        try
        {
            var credentials = HttpClient.GetFromJsonAsync(
                $"Clients/{Client.Id}/FederatedCredentials",
                GeneratedJsonContext.Default.IReadOnlyListFederatedCredentialInfo
            );
            var settings = HttpClient.GetFromJsonAsync(
                "Clients/Federation",
                GeneratedJsonContext.Default.FederationSettings
            );
            _credentials = (await credentials)?.ToList() ?? [];
            _settings = await settings;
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

    private static string ProviderText(FederatedProvider provider) =>
        provider switch
        {
            FederatedProvider.GitHub => "GitHub",
            FederatedProvider.GitLab => "GitLab",
            FederatedProvider.AzureDevOps => "Azure DevOps",
            FederatedProvider.Bitbucket => "Bitbucket",
            FederatedProvider.TeamCity => "TeamCity",
            _ => FederatedCredentialsTexts.ProviderOther,
        };

    private static string SubjectText(FederatedCredentialInfo credential)
    {
        var conditions = string.Join(", ", credential.ClaimConditions.Select(c => $"{c.Key}={c.Value}"));
        return (credential.Subject, conditions) switch
        {
            (null, _) => conditions,
            (_, "") => credential.Subject,
            _ => $"{credential.Subject} ({conditions})",
        };
    }

    private async Task AddAsync()
    {
        var result = await ShowEditDialogAsync(FederatedCredentialsTexts.Add, null);
        if (result != null)
        {
            _credentials.Add(result);
        }
    }

    private async Task EditAsync(FederatedCredentialInfo credential)
    {
        var result = await ShowEditDialogAsync(
            string.Format(CultureInfo.CurrentCulture, FederatedCredentialsTexts.EditItem, credential.Name),
            credential
        );
        if (result != null)
        {
            var index = _credentials.IndexOf(credential);
            if (index >= 0)
            {
                _credentials[index] = result;
            }
        }
    }

    private async Task<FederatedCredentialInfo?> ShowEditDialogAsync(string title, FederatedCredentialInfo? credential)
    {
        var result = await DialogService.ShowPanelAsync<EditFederatedCredentialDialog>(title, options =>
        {
            options.Parameters.Add(nameof(EditFederatedCredentialDialog.ClientId), Client.Id!);
            options.Parameters.Add(nameof(EditFederatedCredentialDialog.Credential), credential);
            options.Parameters.Add(nameof(EditFederatedCredentialDialog.Settings), _settings);
        });
        return result.Cancelled ? null : result.Value as FederatedCredentialInfo;
    }

    private async Task RemoveAsync(FederatedCredentialInfo credential)
    {
        var confirmed = await DialogService.ConfirmAsync(
            FederatedCredentialsTexts.RemoveTitle,
            string.Format(CultureInfo.CurrentCulture, FederatedCredentialsTexts.RemoveQuestion, credential.Name),
            CommonTexts.Remove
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
                $"Clients/{Client.Id}/FederatedCredentials/{credential.Uid}"
            );

            _error = await response.GetErrorResponseAsync();
            if (_error is null)
            {
                _credentials.Remove(credential);
                await Notifications.ShowSuccessAsync(FederatedCredentialsTexts.Removed);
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
