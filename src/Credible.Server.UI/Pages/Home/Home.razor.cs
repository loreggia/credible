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

    private bool _showAudit;
    private bool _summaryLoading = true;
    private IReadOnlyList<RecentChange>? _recentChanges;
    private IReadOnlyList<ExpiringSecretListItem>? _expiring;
    private List<CountTile> _tiles = [];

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

        // what's used most first; the areas the user may not read are left out
        _tiles =
        [
            new("Secrets", new Icons.Regular.Size24.Key(), "/secrets", s => s.Secrets),
            new("Environments", new Icons.Regular.Size24.Layer(), "/environments", s => s.Environments),
        ];
        if (permissions.CanRead(PermissionArea.Clients))
        {
            _tiles.Add(new("Clients", new Icons.Regular.Size24.PlugConnected(), "/clients", s => s.Clients));
        }

        _tiles.Add(new("Folders", new Icons.Regular.Size24.Folder(), "/secrets", s => s.Folders));
        // transforms are stored in folders, so they're counted in the folders the user may read
        _tiles.Add(new("Transforms", new Icons.Regular.Size24.ArrowSwap(), "/secrets", s => s.Transforms));
        if (permissions.CanRead(PermissionArea.Users))
        {
            _tiles.Add(new("Users", new Icons.Regular.Size24.Person(), "/users", s => s.Users));
        }

        if (permissions.CanRead(PermissionArea.UserGroups))
        {
            _tiles.Add(new("User groups", new Icons.Regular.Size24.People(), "/usergroups", s => s.UserGroups));
        }

        // the counts and the lists load independently, so one failing request doesn't hide the others
        var loads = new List<Task> { LoadSummaryAsync(), LoadExpiringAsync() };
        if (_showAudit)
        {
            loads.Add(LoadRecentChangesAsync());
        }

        await Task.WhenAll(loads);
    }

    private async Task LoadSummaryAsync()
    {
        try
        {
            var summary = await HttpClient.GetFromJsonAsync("Home/Summary", GeneratedJsonContext.Default.HomeSummary);
            foreach (var tile in _tiles)
            {
                tile.Count = summary == null ? null : tile.Select(summary);
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (HttpRequestException)
        {
            // the tiles show no count
        }
        finally
        {
            _summaryLoading = false;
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
            // the card isn't shown
            _expiring = [];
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

    private sealed class CountTile(string label, Icon icon, string href, Func<HomeSummary, long?> select)
    {
        public long? Count { get; set; }
        public string Href { get; } = href;
        public Icon Icon { get; } = icon;
        public string Label { get; } = label;
        public Func<HomeSummary, long?> Select { get; } = select;
    }
}
