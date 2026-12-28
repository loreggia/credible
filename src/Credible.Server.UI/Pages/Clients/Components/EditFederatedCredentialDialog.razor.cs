using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Components;

public partial class EditFederatedCredentialDialog
{
    private static readonly string[] ProviderNames =
    [
        nameof(FederatedProvider.GitHub),
        nameof(FederatedProvider.GitLab),
        nameof(FederatedProvider.AzureDevOps),
        nameof(FederatedProvider.Bitbucket),
        nameof(FederatedProvider.TeamCity),
        nameof(FederatedProvider.Generic),
    ];

    private const string BuildConfigurationScope = "BuildConfiguration";
    private const string ProjectScope = "Project";
    private static readonly string[] TeamCityScopes = [BuildConfigurationScope, ProjectScope];

    private static readonly string[] GitHubKindNames =
    [
        nameof(GitHubRunKind.Branch),
        nameof(GitHubRunKind.Tag),
        nameof(GitHubRunKind.Environment),
        nameof(GitHubRunKind.PullRequest),
    ];

    private const string BranchRef = "Branch";
    private const string TagRef = "Tag";
    private static readonly string[] RefTypes = [BranchRef, TagRef];

    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private ErrorResponse? _error;
    private bool _isLoading;

    /// <summary>
    /// The client the credential belongs to.
    /// </summary>
    [Parameter, EditorRequired]
    public string ClientId { get; set; } = null!;

    /// <summary>
    /// The credential to edit, null to add one.
    /// </summary>
    [Parameter]
    public FederatedCredentialInfo? Credential { get; set; }

    /// <summary>
    /// The server's federation settings, for the default audience and the allowed issuers.
    /// </summary>
    [Parameter]
    public FederationSettings? Settings { get; set; }

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    private FederatedCredentialForm Form { get; set; } = new();

    private string AudienceMessage =>
        Settings == null
            ? FederatedCredentialsTexts.AudienceMessage
            : string.Format(
                CultureInfo.CurrentCulture,
                FederatedCredentialsTexts.AudienceMessageDefault,
                Settings.DefaultAudience
            );

    private string IssuerMessage =>
        Settings == null || Settings.Issuers.Count == 0
            ? FederatedCredentialsTexts.IssuerMessage
            : string.Format(
                CultureInfo.CurrentCulture,
                FederatedCredentialsTexts.IssuerMessageAllowed,
                string.Join(", ", Settings.Issuers.Values)
            );

    protected override void OnInitialized()
    {
        // once: the dialog provider sets the parameters again when another dialog opens or closes
        Form = Credential == null ? FederatedCredentialForm.New(Settings) : FederatedCredentialForm.From(Credential);
    }

    private static string ProviderText(string provider) =>
        provider switch
        {
            nameof(FederatedProvider.GitHub) => "GitHub Actions",
            nameof(FederatedProvider.GitLab) => "GitLab CI/CD",
            nameof(FederatedProvider.AzureDevOps) => "Azure Pipelines",
            nameof(FederatedProvider.Bitbucket) => "Bitbucket Pipelines",
            nameof(FederatedProvider.TeamCity) => "TeamCity",
            _ => FederatedCredentialsTexts.ProviderOtherIssuer,
        };

    private static string GitHubKindText(string kind) =>
        kind switch
        {
            nameof(GitHubRunKind.Branch) => FederatedCredentialsTexts.Branch,
            nameof(GitHubRunKind.Tag) => FederatedCredentialsTexts.Tag,
            nameof(GitHubRunKind.Environment) => CommonTexts.Environment,
            _ => FederatedCredentialsTexts.PullRequests,
        };

    private static string RefTypeText(bool isTag) =>
        isTag ? FederatedCredentialsTexts.Tag : FederatedCredentialsTexts.Branch;

    private static string TeamCityScopeText(bool isProject) =>
        isProject ? FederatedCredentialsTexts.Project : FederatedCredentialsTexts.BuildConfiguration;

    private void OnProviderChanged(string? value)
    {
        if (Enum.TryParse<FederatedProvider>(value, out var provider))
        {
            if (Form.CustomSubject || Form.Provider is FederatedProvider.Generic or FederatedProvider.AzureDevOps)
            {
                // the subject written for one CI system doesn't fit another
                Form.Subject = "";
                Form.CustomSubject = false;
            }

            Form.Provider = provider;
        }
    }

    private Task CancelAsync() => Dialog.CancelAsync();

    private async Task SubmitAsync()
    {
        _error = null;
        _isLoading = true;

        try
        {
            var request = Form.ToRequest(ClientId, Credential?.Uid);
            using var response =
                Credential == null
                    ? await HttpClient.PostAsJsonAsync(
                        $"Clients/{ClientId}/FederatedCredentials",
                        request,
                        GeneratedJsonContext.Default.SaveFederatedCredentialRequest
                    )
                    : await HttpClient.PutAsJsonAsync(
                        $"Clients/{ClientId}/FederatedCredentials/{Credential.Uid}",
                        request,
                        GeneratedJsonContext.Default.SaveFederatedCredentialRequest
                    );

            _error = await response.GetErrorResponseAsync();
            if (_error is null)
            {
                var result = await response.Content.ReadFromJsonAsync(
                    GeneratedJsonContext.Default.FederatedCredentialInfo
                );
                await Notifications.ShowSuccessAsync(CommonTexts.ChangesSaved);
                await Dialog.CloseAsync(DialogResult.Ok(result));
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
