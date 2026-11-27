using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using MudBlazor.Services;

namespace Credible.Server.UI.Tests;

/// <summary>
/// The base class of the component tests: a bUnit context per test with the MudBlazor services. JS interop runs in
/// loose mode, so MudBlazor's own calls return defaults; the tests set up the modules and calls they check.
/// </summary>
public abstract partial class UiTest : IAsyncDisposable
{
    protected UiTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddMudServices(options => options.PopoverOptions.CheckForPopoverProvider = false);
    }

    protected BunitContext Context { get; } = new();

    /// <summary>
    /// The messages of the snackbars shown so far.
    /// </summary>
    protected IEnumerable<string> SnackbarMessages =>
        Context.Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message ?? "");

    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        GC.SuppressFinalize(this);
    }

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

    /// <summary>
    /// Finds the button that shows the MudBlazor <paramref name="icon"/>, by the icon's SVG paths.
    /// </summary>
    /// <param name="component">The rendered component.</param>
    /// <param name="icon">The icon, e.g. <c>Icons.Material.Filled.ContentCopy</c>.</param>
    protected static IElement FindIconButton(IRenderedComponent<IComponent> component, string icon)
    {
        var paths = PathData().Matches(icon).Select(m => m.Groups[1].Value).Where(d => d != "M0 0h24v24H0z").ToList();
        return component
            .FindAll("button")
            .Single(b => paths.All(d => b.InnerHtml.Contains(d, StringComparison.Ordinal)));
    }

    [GeneratedRegex("d=\"([^\"]+)\"")]
    private static partial Regex PathData();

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
