using System.Text.Json.Serialization.Metadata;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Home;

public partial class Home
{
    private const int AuditPageSize = 50;
    private const int RecentAuditCount = 5;

    /// <summary>
    /// The audit's user for changes without a signed-in user, e.g. registering the UI's client on startup.
    /// </summary>
    private const string SystemAuditUser = "Unknown";

    /// <summary>
    /// The table that gets an entry on every sign-in.
    /// </summary>
    private const string SignInAuditTable = "OpenIddictAuthorizations";

    private bool _showAudit;
    private IReadOnlyList<AuditListItem>? _recentAudit;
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

        _tiles =
        [
            new("Folders", new Icons.Regular.Size24.Folder(), "/secrets", () =>
                CountAsync("Folders", GeneratedJsonContext.Default.ListResponseFolderListItem)
            ),
            // transforms are stored in folders, so they're counted in the folders the user may read
            new("Transforms", new Icons.Regular.Size24.ArrowSwap(), "/secrets", () =>
                CountAsync("Transforms", GeneratedJsonContext.Default.ListResponseTransformListItem)
            ),
        ];

        if (permissions.CanRead(PermissionArea.Clients))
        {
            _tiles.Add(
                new("Clients", new Icons.Regular.Size24.PlugConnected(), "/clients", () =>
                    CountAsync("Clients", GeneratedJsonContext.Default.ListResponseClientListItem)
                )
            );
        }

        if (permissions.CanRead(PermissionArea.Users))
        {
            _tiles.Add(
                new("Users", new Icons.Regular.Size24.Person(), "/users", () =>
                    CountAsync("Users", GeneratedJsonContext.Default.ListResponseUserListItem)
                )
            );
        }

        if (permissions.CanRead(PermissionArea.UserGroups))
        {
            _tiles.Add(
                new("User Groups", new Icons.Regular.Size24.People(), "/usergroups", () =>
                    CountAsync("UserGroups", GeneratedJsonContext.Default.ListResponseUserGroupListItem)
                )
            );
        }

        // the tiles and the audit list load independently, so one failing request doesn't hide the others
        var loads = _tiles.Select(LoadTileAsync).ToList();
        loads.Add(LoadExpiringAsync());
        if (_showAudit)
        {
            loads.Add(LoadRecentAuditAsync());
        }

        await Task.WhenAll(loads);
    }

    private async Task<long?> CountAsync<T>(string path, JsonTypeInfo<ListResponse<T>> typeInfo)
    {
        // one item is enough: the response has the total count
        var response = await HttpClient.GetFromJsonAsync(path, new { PageIndex = 0, PageSize = 1 }, typeInfo);
        return response?.TotalCount;
    }

    private async Task LoadTileAsync(CountTile tile)
    {
        try
        {
            tile.Count = await tile.Load();
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (HttpRequestException)
        {
            tile.Failed = true;
        }
        finally
        {
            tile.IsLoading = false;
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

    private async Task LoadRecentAuditAsync()
    {
        try
        {
            // the latest page, without the entries that every sign-in and server start writes
            var response = await HttpClient.GetFromJsonAsync(
                "Audit",
                new AuditListRequest { PageIndex = 0, PageSize = AuditPageSize },
                GeneratedJsonContext.Default.ListResponseAuditListItem
            );
            _recentAudit = (response?.Items ?? [])
                .Where(a => a.Table != SignInAuditTable && a.UserId != SystemAuditUser)
                .Take(RecentAuditCount)
                .ToList();
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (HttpRequestException)
        {
            _recentAudit = [];
        }
    }

    private sealed class CountTile(string label, Icon icon, string href, Func<Task<long?>> load)
    {
        public long? Count { get; set; }
        public bool Failed { get; set; }
        public string Href { get; } = href;
        public Icon Icon { get; } = icon;
        public bool IsLoading { get; set; } = true;
        public string Label { get; } = label;
        public Func<Task<long?>> Load { get; } = load;
    }
}
