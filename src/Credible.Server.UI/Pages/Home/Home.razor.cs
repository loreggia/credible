using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Home;

public partial class Home
{
    private const int RecentChangesCount = 5;

    /// <summary>
    /// How many expiring secrets the Needs attention card lists; a link opens all of them.
    /// </summary>
    private const int NeedsAttentionCount = 5;

    private bool _showAudit;
    private HomeSetup? _setup;
    private IReadOnlyList<RecentChange>? _recentChanges;
    private IReadOnlyList<ExpiringSecretListItem>? _expiring;
    private bool _expiringFailed;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    public IPermissionsService PermissionsService { get; set; } = null!;

    /// <summary>
    /// The CLI configuration and a first command, with the URL of this server.
    /// </summary>
    private string CliExample => $"""
        export Credible__Server__Url={NavigationManager.BaseUri.TrimEnd('/')}
        export Credible__Authentication__ClientId=<client id>
        export Credible__Authentication__ClientKey="$(cat client-key.pem)"
        credible test-connection
        credible secret list
        credible secret get --secret <folder>/<secret>
        """;

    protected override async Task OnInitializedAsync()
    {
        var permissions = await PermissionsService.GetAsync();
        _showAudit = permissions.CanRead(PermissionArea.Audit);

        // the cards load independently, so one failing request doesn't hide the others
        var loads = new List<Task> { LoadSetupAsync(), LoadExpiringAsync() };
        if (_showAudit)
        {
            loads.Add(LoadRecentChangesAsync());
        }

        await Task.WhenAll(loads);
    }

    private async Task LoadSetupAsync()
    {
        try
        {
            _setup = await HttpClient.GetFromJsonAsync("Home/Setup", GeneratedJsonContext.Default.HomeSetup);
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (HttpRequestException)
        {
            // the steps are shown, collapsed
            _setup = new HomeSetup(true, true);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private async Task LoadExpiringAsync()
    {
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Secrets/Expiring",
                GeneratedJsonContext.Default.ListResponseExpiringSecretListItem
            );
            _expiring = response?.Items;
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (HttpRequestException)
        {
            _expiringFailed = true;
        }
        finally
        {
            StateHasChanged();
        }
    }

    private async Task LoadRecentChangesAsync()
    {
        try
        {
            // without the entries every sign-in and server start writes, and with the names of what changed
            _recentChanges = await HttpClient.GetFromJsonAsync(
                $"Home/RecentChanges?count={RecentChangesCount}",
                GeneratedJsonContext.Default.IReadOnlyListRecentChange
            ) ?? [];
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (HttpRequestException)
        {
            _recentChanges = [];
        }
    }

    /// <summary>
    /// The expiry relative to <paramref name="now"/>, e.g. "Expires in 6 days" or "Expired 2 days ago".
    /// </summary>
    /// <param name="expiry">The expiry.</param>
    /// <param name="now">The current time.</param>
    public static string RelativeExpiry(SecretExpiry expiry, DateTimeOffset now)
    {
        if (!expiry.IsExpired && expiry.ExpiresAt > now)
        {
            return SecretExpiryText.Of(expiry);
        }

        return (int)(now - expiry.ExpiresAt).TotalDays switch
        {
            0 => HomeTexts.ExpiredToday,
            1 => HomeTexts.ExpiredOneDayAgo,
            var days => string.Format(CultureInfo.CurrentCulture, HomeTexts.ExpiredDaysAgo, days),
        };
    }
}
