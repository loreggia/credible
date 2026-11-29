using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Search.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Search;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using static Credible.Shared.Models.Search.SearchQueryParser;

namespace Credible.Server.UI.Pages.Search;

/// <summary>
/// All results of a search. The filter controls and the query text stay in sync: a control sets its operator in the
/// query, and the query's operators show in the controls. The URL carries the query, so a search can be bookmarked.
/// </summary>
public partial class SearchPage : IDisposable
{
    public const int Take = 50;

    private static readonly IReadOnlyList<SearchFilterOption> StatusOptions =
    [
        new("", "Any"),
        new(Statuses.Active, "Active"),
        new(Statuses.Expiring, "Expiring soon"),
        new(Statuses.Expired, "Expired"),
        new(Statuses.Revoked, "Revoked"),
    ];

    private static readonly IReadOnlyList<SearchFilterOption> TypeOptions =
    [
        new("", "Any"),
        new(Types.Folder, "Folders"),
        new(Types.Secret, "Secrets"),
        new(Types.Value, "Values"),
        new(Types.File, "Files"),
        new(Types.Transform, "Transforms"),
        new(Types.User, "Users"),
        new(Types.Group, "User groups"),
        new(Types.Client, "Clients"),
        new(Types.Role, "Roles"),
    ];

    private static readonly IReadOnlyList<SearchFilterOption> UpdatedOptions =
    [
        new("", "Any time"),
        new("<1d", "Last day"),
        new("<7d", "Last 7 days"),
        new("<30d", "Last 30 days"),
        new(">90d", "Over 90 days ago"),
    ];

    private IReadOnlyList<SearchFilterOption> _environmentOptions = [new("", "Any")];
    private string? _error;
    private bool _isLoading;
    private SearchQuery _query = SearchQuery.Empty;
    private SearchResponse? _response;
    private CancellationTokenSource? _searchCancellation;
    private string? _shownQ;
    private string? _text;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// The query, e.g. <c>is:expiring env:production</c>.
    /// </summary>
    [SupplyParameterFromQuery]
    public string? Q { get; set; }

    public void Dispose()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        GC.SuppressFinalize(this);
    }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Environments",
                GeneratedJsonContext.Default.ListResponseEnvironmentListItem
            );
            _environmentOptions =
            [
                new("", "Any"),
                .. response?.Items.Select(e => new SearchFilterOption(e.Name, e.Name)) ?? [],
            ];
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (HttpRequestException ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        // the page changes the URL itself as the query changes; only a query from elsewhere is applied here
        if (Q == _shownQ)
        {
            return;
        }

        _shownQ = Q;
        _text = Q;
        await ApplyAsync(Q);
    }

    /// <summary>
    /// The value a control shows: the query's operator, if it has one (and the control offers it).
    /// </summary>
    private string Current(string key) => _query.GetValue(key) ?? "";

    private async Task ApplyAsync(string? text)
    {
        if (!TryParse(text, out var query, out var error))
        {
            _error = error;
            _response = null;
            return;
        }

        _error = null;
        _query = query;
        await SearchAsync();
    }

    private async Task FilterChangedAsync(string key, string? value)
    {
        if ((value ?? "") == Current(key))
        {
            return;
        }

        _query = _query.With(key, value);
        _text = _query.ToString();
        _error = null;
        ShowInUrl();
        await SearchAsync();
    }

    private async Task SearchAsync()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var cancellationToken = _searchCancellation.Token;

        if (_query.IsEmpty)
        {
            _response = null;
            _isLoading = false;
            return;
        }

        try
        {
            _isLoading = true;
            using var response = await HttpClient.GetAsync(
                $"Search?q={Uri.EscapeDataString(_query.ToString())}&take={Take}",
                cancellationToken
            );
            if (await response.GetErrorResponseAsync() is { } error)
            {
                _error = error.Message;
                _response = null;
                return;
            }

            _response = await response.Content.ReadFromJsonAsync(
                GeneratedJsonContext.Default.SearchResponse,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // a newer search replaced this one
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                _isLoading = false;
            }
        }
    }

    private void ShowInUrl()
    {
        _shownQ = string.IsNullOrWhiteSpace(_text) ? null : _text;
        var uri = NavigationManager.GetUriWithQueryParameter("q", _shownQ);
        NavigationManager.NavigateTo(uri, replace: true);
    }

    private async Task TextChangedAsync(string? text)
    {
        _text = text;
        ShowInUrl();
        await ApplyAsync(text);
    }
}
