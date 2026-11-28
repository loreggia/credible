using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Environments.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;

namespace Credible.Server.UI.Pages.Environments.Components;

public partial class EditEnvironmentDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private ErrorResponse? _error;
    private bool _isLoading;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    /// <summary>
    /// The environment to edit; one without a uid is created.
    /// </summary>
    [Parameter, EditorRequired]
    public EnvironmentModel Environment { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    private Task CancelAsync() => Dialog.CancelAsync();

    private async Task SubmitAsync()
    {
        _error = null;

        _isLoading = true;

        try
        {
            using var response = Environment.Uid is { } uid
                ? await HttpClient.PutAsJsonAsync(
                    $"Environments/{uid}",
                    new UpdateEnvironmentRequest(
                        uid,
                        Environment.Name!,
                        Environment.Description,
                        Environment.SortOrder
                    ),
                    GeneratedJsonContext.Default.UpdateEnvironmentRequest
                )
                : await HttpClient.PostAsJsonAsync(
                    "Environments",
                    new CreateEnvironmentRequest(Environment.Name!, Environment.Description, Environment.SortOrder),
                    GeneratedJsonContext.Default.CreateEnvironmentRequest
                );

            _error = await response.GetErrorResponseAsync();

            if (_error is null)
            {
                await Notifications.ShowSuccessAsync("Changes saved.");
                await Dialog.CloseAsync();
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
