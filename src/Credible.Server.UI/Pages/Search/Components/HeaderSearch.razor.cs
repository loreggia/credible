using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Search.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Search;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Pages.Search.Components;

/// <summary>
/// The search box in the header. As you type, it suggests operators (<c>is:</c> → <c>is:expired</c>, …) and shows
/// the first results of each type; ↑/↓ pick one, Enter opens it (or the search page), Esc closes the list. Ctrl+K and
/// <c>/</c> focus the box.
/// </summary>
public partial class HeaderSearch : IAsyncDisposable
{
    public const string InputId = "header-search-input";
    public const string ListId = "header-search-results";
    public const string ModulePath = "./js/components/HeaderSearch.js";

    private int _active = -1;
    private bool _expanded;
    private bool _focusOnRender;
    private IReadOnlyList<string>? _environments;
    private string? _error;
    private bool _isLoading;
    private IJSObjectReference? _module;
    private bool _open;
    private List<Option> _options = [];
    private SearchResponse? _response;
    private CancellationTokenSource? _searchCancellation;
    private IReadOnlyList<SearchSuggestion> _suggestions = [];
    private string? _text;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    private bool HasContent => _error != null || _options.Count > 0 || _isLoading || _response != null;

    public async ValueTask DisposeAsync()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        if (_module != null)
        {
            try
            {
                await _module.InvokeVoidAsync("unregister", InputId);
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // the page is gone, and its listeners with it
            }
        }

        GC.SuppressFinalize(this);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusOnRender)
        {
            // the box is shown now that it's expanded
            _focusOnRender = false;
            await FocusAsync();
        }

        if (!firstRender)
        {
            return;
        }

        try
        {
            _module = await JsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            await _module.InvokeVoidAsync("register", InputId);
        }
        catch (JSException ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private static string OptionId(int index) => $"header-search-option-{index}";

    private void Close()
    {
        _open = false;
        _active = -1;
        _expanded = false;
    }

    /// <summary>
    /// Opens the box over the header from the button that stands in for it on a phone, and focuses it.
    /// </summary>
    private void Expand()
    {
        _expanded = true;
        _focusOnRender = true;
    }

    private async Task FocusAsync()
    {
        if (_module == null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync("focus", InputId);
        }
        catch (JSException)
        {
            // the box just isn't focused again
        }
    }

    private async Task<IReadOnlyList<string>> GetEnvironmentsAsync()
    {
        if (_environments != null)
        {
            return _environments;
        }

        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Environments",
                GeneratedJsonContext.Default.ListResponseEnvironmentListItem
            );
            _environments = response?.Items.Select(e => e.Name).ToList() ?? [];
        }
        catch (Exception ex) when (ex is HttpRequestException or AccessTokenNotAvailableException)
        {
            // the env: values just aren't suggested
            _environments = [];
        }

        return _environments;
    }

    private async Task OnKeyDownAsync(KeyboardEventArgs e)
    {
        switch (e.Key)
        {
            case "ArrowDown":
                _open = true;
                _active = _options.Count == 0 ? -1 : Math.Min(_active + 1, _options.Count - 1);
                break;

            case "ArrowUp":
                _active = Math.Max(_active - 1, -1);
                break;

            case "Escape":
                Close();
                break;

            case "Enter":
                if (_active >= 0 && _active < _options.Count)
                {
                    await SelectAsync(_options[_active]);
                }
                else if (!string.IsNullOrWhiteSpace(_text) && _error == null)
                {
                    ShowAll();
                }

                break;
        }
    }

    private void Open() => _open = true;

    private void RebuildOptions()
    {
        var options = _suggestions
            .Select(s => new Option(s.Label, s.Description, SearchTexts.Operators) { Suggestion = s })
            .ToList();

        if (_response != null)
        {
            foreach (var group in _response.Groups)
            {
                var title = SearchResultTypes.Title(group.Type);
                options.AddRange(
                    group.Items.Select(r => new Option(r.Name, r.Path ?? SearchResultTypes.Name(group.Type), title)
                    {
                        Result = r,
                    })
                );
            }

            if (_response.Groups.Count > 0)
            {
                var total = _response.Groups.Sum(g => g.TotalCount);
                options.Add(
                    new Option(string.Format(CultureInfo.CurrentCulture, SearchTexts.AllResults, total), null, null)
                    {
                        IsShowAll = true,
                    }
                );
            }
        }

        _options = options;
        _active = Math.Min(_active, _options.Count - 1);
    }

    private async Task SearchAsync(string text)
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var cancellationToken = _searchCancellation.Token;

        try
        {
            _isLoading = true;
            using var response = await HttpClient.GetAsync(
                $"Search?q={Uri.EscapeDataString(text)}&take={SearchRequest.DefaultTake}",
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
            return;
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex) when (ex.ToErrorResponse() is { } error)
        {
            _error = error.Message;
            _response = null;
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                _isLoading = false;
            }
        }

        RebuildOptions();
    }

    private async Task SelectAsync(Option option)
    {
        if (option.Suggestion is { } suggestion)
        {
            await TextChangedAsync(suggestion.Text);
            await FocusAsync();
            return;
        }

        if (option.IsShowAll)
        {
            ShowAll();
            return;
        }

        if (option.Result is { } result)
        {
            Close();
            NavigationManager.NavigateTo(result.Route);
        }
    }

    private void ShowAll()
    {
        Close();
        NavigationManager.NavigateTo($"/search?q={Uri.EscapeDataString(_text ?? "")}");
    }

    private async Task TextChangedAsync(string? text)
    {
        _text = text;
        _open = true;
        _active = -1;
        _error = null;

        var environments =
            text?.Contains("env:", StringComparison.OrdinalIgnoreCase) == true ? await GetEnvironmentsAsync() : null;
        _suggestions = SearchSuggestions.For(text, environments);

        // the query is checked here first, so a typo shows at once without a request
        if (!SearchQueryParser.TryParse(text, out var query, out var parseError))
        {
            // an operator that's still being typed, e.g. "is:ex", isn't an error yet
            _error = _suggestions.Count > 0 ? null : parseError;
            _response = null;
            RebuildOptions();
            return;
        }

        if (query.IsEmpty)
        {
            _searchCancellation?.Cancel();
            _response = null;
            _isLoading = false;
            RebuildOptions();
            return;
        }

        RebuildOptions();
        await SearchAsync(text!);
    }

    /// <summary>
    /// An entry of the list: a suggested operator, a result, or the link to all results.
    /// </summary>
    private sealed record Option(string Label, string? Detail, string? Group)
    {
        public bool IsShowAll { get; init; }
        public SearchResult? Result { get; init; }
        public SearchSuggestion? Suggestion { get; init; }
    }
}
