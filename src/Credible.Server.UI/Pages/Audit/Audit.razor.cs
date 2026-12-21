using Credible.Server.UI.Pages.Audit.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Audit;

public partial class Audit
{
    private static readonly IReadOnlyList<AuditFilterOption> TypeOptions =
    [
        new("", "Any"),
        .. new[] { AuditType.Create, AuditType.Update, AuditType.Delete, AuditType.Login, AuditType.Read }.Select(
            t => new AuditFilterOption(t.ToString("G"), t.ToString("G"))
        ),
    ];

    private static readonly IReadOnlyList<AuditFilterOption> EntityOptions =
    [
        new("", "Any"),
        .. AuditEntities.Names.Select(n => new AuditFilterOption(n, n)),
    ];

    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };

    // the selects' "Any" option is the empty value
    private string _entity = "";
    private DateOnly? _from;
    private FluentDataGrid<AuditListItem> _grid = null!;
    private string? _searchValue;
    private DateOnly? _to;
    private string _type = "";
    private string _user = "";
    private IReadOnlyList<AuditFilterOption> _userOptions = [new("", "Any")];
    private bool _usersLoaded;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    private bool HasFilters =>
        _from != null
        || _to != null
        || !string.IsNullOrEmpty(_type)
        || !string.IsNullOrEmpty(_user)
        || !string.IsNullOrEmpty(_entity);

    private bool IsDateRangeInvalid => _from != null && _to != null && _to < _from;

    private static bool HasAffectedColumns(AuditListItem item)
    {
        return !string.IsNullOrEmpty(item.AffectedColumns) && item.AffectedColumns != "[]";
    }

    private static bool HasDetails(AuditListItem item)
    {
        return !string.IsNullOrEmpty(item.PrimaryKey)
            || HasAffectedColumns(item)
            || !string.IsNullOrEmpty(item.OldValues)
            || !string.IsNullOrEmpty(item.NewValues);
    }

    /// <summary>
    /// The start of <paramref name="date"/> in the browser's time zone.
    /// </summary>
    private static DateTimeOffset StartOfDay(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local));

    private async Task ClearFiltersAsync()
    {
        _from = null;
        _to = null;
        _type = "";
        _user = "";
        _entity = "";
        await RefreshAsync();
    }

    private Task CollapseAllAsync() => _grid.CollapseAllRowDetailsAsync();

    private async Task EntityChangedAsync(string? value)
    {
        _entity = value ?? "";
        await RefreshAsync();
    }

    private Task ExpandAllAsync() => _grid.ExpandAllRowDetailsAsync();

    private async Task FromChangedAsync(DateOnly? value)
    {
        _from = value;
        await RefreshAsync();
    }

    private async ValueTask<GridItemsProviderResult<AuditListItem>> GetDataAsync(
        GridItemsProviderRequest<AuditListItem> gridRequest
    )
    {
        try
        {
            await LoadUsersAsync(gridRequest.CancellationToken);

            if (IsDateRangeInvalid)
            {
                return GridRequestExtensions.EmptyGridResult<AuditListItem>();
            }

            // the dates are whole days in the browser's time zone, the To date included
            var request = new AuditListRequest
            {
                Filter = _searchValue,
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                From = _from is { } from ? StartOfDay(from) : null,
                To = _to is { } to ? StartOfDay(to.AddDays(1)) : null,
                Type = Enum.TryParse<AuditType>(_type, out var type) ? type : null,
                User = string.IsNullOrEmpty(_user) ? null : _user,
                Entity = string.IsNullOrEmpty(_entity) ? null : _entity,
            };
            var response = await HttpClient.GetFromJsonAsync(
                "Audit",
                request,
                GeneratedJsonContext.Default.ListResponseAuditListItem,
                gridRequest.CancellationToken
            );

            if (response != null)
            {
                return response.Items.ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<AuditListItem>();
    }

    /// <summary>
    /// Loads the users of the user filter, once: the grid only asks for its data when the audit log may be read.
    /// </summary>
    private async Task LoadUsersAsync(CancellationToken cancellationToken)
    {
        if (_usersLoaded)
        {
            return;
        }

        _usersLoaded = true;
        var users = await HttpClient.GetFromJsonAsync(
            "Audit/Users",
            GeneratedJsonContext.Default.ListAuditUser,
            cancellationToken
        );
        _userOptions = [new("", "Any"), .. users?.Select(u => new AuditFilterOption(u.Id, u.Name)) ?? []];
        StateHasChanged();
    }

    private async Task RefreshAsync()
    {
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await RefreshAsync();
    }

    private async Task ToChangedAsync(DateOnly? value)
    {
        _to = value;
        await RefreshAsync();
    }

    private async Task TypeChangedAsync(string? value)
    {
        _type = value ?? "";
        await RefreshAsync();
    }

    private async Task UserChangedAsync(string? value)
    {
        _user = value ?? "";
        await RefreshAsync();
    }
}
