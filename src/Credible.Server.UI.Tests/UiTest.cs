using AngleSharp.Dom;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Tests;

/// <summary>
/// The base class of the component tests: a bUnit context per test with the Fluent UI services. JS interop runs in
/// loose mode, so Fluent UI's own calls return defaults; the tests set up the modules and calls they check. Toasts
/// are rendered by the Fluent UI providers, see <see cref="ToastMessages" />; render the components with <see cref="Render{TComponent}" />.
/// </summary>
public abstract class UiTest : IAsyncDisposable
{
    private IRenderedComponent<FluentProviders>? _providers;

    protected UiTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddFluentUIComponents();
        Context.Services.AddSingleton<IPermissionsService>(_permissions);
    }

    private readonly TestPermissionsService _permissions = new();

    /// <summary>
    /// Sets what the signed-in user may do, as the server reports it; by default an administrator.
    /// </summary>
    /// <param name="permissions">The user's permissions.</param>
    protected void UsePermissions(UserPermissions permissions) => _permissions.Permissions = permissions;

    /// <summary>
    /// Sets the levels of a user who isn't an administrator.
    /// </summary>
    /// <param name="levels">The levels per area; missing areas are denied.</param>
    protected void UsePermissions(params (PermissionArea Area, PermissionLevel Level)[] levels) =>
        UsePermissions(new UserPermissions(false, levels.ToDictionary(l => l.Area, l => l.Level)));

    protected BunitContext Context { get; } = new();

    /// <summary>
    /// The Fluent UI providers (dialogs, toasts, tooltips, ...), as in the app's layout.
    /// </summary>
    protected IRenderedComponent<FluentProviders> Providers => _providers ??= Context.Render<FluentProviders>();

    /// <summary>
    /// The titles of the toasts shown so far.
    /// </summary>
    protected IReadOnlyList<string> ToastMessages =>
        Providers.FindAll("fluent-toast-b [id$='-title']").Select(t => t.TextContent.Trim()).ToList();

    /// <summary>
    /// Renders a component after the Fluent UI providers, so that its toasts and dialogs are shown.
    /// </summary>
    /// <param name="parameterBuilder">Sets the component's parameters.</param>
    protected IRenderedComponent<TComponent> Render<TComponent>(
        Action<ComponentParameterCollectionBuilder<TComponent>>? parameterBuilder = null
    )
        where TComponent : IComponent
    {
        _ = Providers;
        return Context.Render(parameterBuilder);
    }

    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// The text of the error panel a dialog shows (its message and validation errors), or null when none is shown.
    /// </summary>
    /// <param name="component">The rendered dialog or component.</param>
    protected static string? FormErrorText(IRenderedComponent<IComponent> component) =>
        component.FindAll("[data-testid='form-error']").SingleOrDefault()?.TextContent.Trim();

    /// <summary>
    /// Finds the element with the accessible name <paramref name="label" />, e.g. an icon-only button.
    /// </summary>
    /// <param name="component">The rendered component.</param>
    /// <param name="label">The element's <c>aria-label</c>.</param>
    protected static IElement FindByLabel(IRenderedComponent<IComponent> component, string label) =>
        component.FindAll("[aria-label]").Single(e => e.GetAttribute("aria-label") == label);

    /// <summary>
    /// Finds the menu items with the text <paramref name="text" />, e.g. the items of the rows' "More actions" menus.
    /// </summary>
    /// <param name="component">The rendered component.</param>
    /// <param name="text">The menu item's text.</param>
    protected static IReadOnlyList<IElement> FindMenuItems(IRenderedComponent<IComponent> component, string text) =>
        component.FindAll("fluent-menu-item").Where(e => e.TextContent.Trim() == text).ToList();

    /// <summary>
    /// Clicks a menu item: Fluent's menu items raise a <c>menuitemchange</c> event, not a click.
    /// </summary>
    /// <param name="item">The <c>fluent-menu-item</c> element, e.g. from <see cref="FindMenuItems" />.</param>
    protected static Task ClickMenuItemAsync(IElement item) =>
        item.TriggerEventAsync(
            "onmenuitemchange",
            new MenuItemEventArgs { Id = item.Id ?? "", Text = item.TextContent.Trim() }
        );

    /// <summary>
    /// The number of times the JS module at <paramref name="path"/> was imported.
    /// </summary>
    /// <param name="path">The module's path, as the component imports it.</param>
    protected int ImportCount(string path) =>
        Context.JSInterop.Invocations["import"].Count(i => Equals(i.Arguments.FirstOrDefault(), path));

    /// <summary>
    /// Lets the import of the JS module at <paramref name="path"/> fail, e.g. because the file wasn't found.
    /// </summary>
    /// <param name="path">The module's path, as the component imports it.</param>
    /// <param name="message">The error message.</param>
    protected void FailImport(string path, string message) =>
        Context.JSInterop.AddInvocationHandler(new FailingImportHandler(path, message));

    private sealed class TestPermissionsService : IPermissionsService
    {
        public UserPermissions Permissions { get; set; } = new(true, new Dictionary<PermissionArea, PermissionLevel>());

        public Task<UserPermissions> GetAsync() => Task.FromResult(Permissions);
    }

    private sealed class FailingImportHandler : JSRuntimeInvocationHandlerBase<IJSObjectReference>
    {
        public FailingImportHandler(string path, string message)
            : base(
                i => i.Identifier == "import" && Equals(i.Arguments.FirstOrDefault(), path),
                isCatchAllHandler: false
            )
        {
            SetExceptionBase(new JSException(message));
        }
    }
}
