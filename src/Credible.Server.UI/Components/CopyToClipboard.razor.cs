using Credible.Server.UI.Extensions;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Components;

public partial class CopyToClipboard : IAsyncDisposable
{
    private static readonly Icon CopiedIcon = new Icons.Regular.Size20.Checkmark();
    private static readonly Icon CopyIcon = new Icons.Regular.Size20.Copy();

    private bool _copied;
    private IJSObjectReference? _jsModule;

    /// <summary>
    /// Shows only the copy button, e.g. in a code block that shows the text itself.
    /// </summary>
    [Parameter]
    public bool ButtonOnly { get; set; }

    [Parameter]
    public string? Class { get; set; }

    /// <summary>
    /// The text shown in place of <see cref="Text" /> with <see cref="Inline" />, e.g. the start of a long ID; the
    /// whole text is its tooltip and is what's copied.
    /// </summary>
    [Parameter]
    public string? DisplayText { get; set; }

    [Parameter]
    public bool FullWidth { get; set; }

    [Inject]
    public IJSRuntime JSRuntime { get; set; } = null!;

    /// <summary>
    /// Shows the text as plain text followed by the copy button instead of in a read-only field, e.g. in a grid cell.
    /// </summary>
    [Parameter]
    public bool Inline { get; set; }

    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    /// Shows the text in a text area that grows with its lines, e.g. for JSON or several commands.
    /// </summary>
    [Parameter]
    public bool Multiline { get; set; }

    /// <summary>
    /// Shows the text in a monospace font, e.g. for commands.
    /// </summary>
    [Parameter]
    public bool Monospace { get; set; }

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Parameter]
    public string? Style { get; set; }

    [Parameter]
    public string? Text { get; set; }

    public async ValueTask DisposeAsync()
    {
        if (_jsModule != null)
        {
            await _jsModule.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _jsModule = await JSRuntime.InvokeAsync<IJSObjectReference>("import", "./js/components/CopyToClipboard.js");
        }
        catch (JSException ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private async Task OnCopy()
    {
        if (string.IsNullOrEmpty(Text) || _jsModule == null)
        {
            return;
        }

        try
        {
            await _jsModule.InvokeVoidAsync("copyToClipboard", Text);
        }
        catch (JSException)
        {
            await Notifications.ShowErrorAsync("Could not copy to the clipboard.");
            return;
        }

        // show a checkmark for a moment as feedback (the component renders while waiting and when done)
        _copied = true;
        await Task.Delay(TimeSpan.FromSeconds(2));
        _copied = false;
    }
}
