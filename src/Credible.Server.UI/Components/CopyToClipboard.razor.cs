using Credible.Server.UI.Extensions;
using Microsoft.JSInterop;
using MudBlazor;

namespace Credible.Server.UI.Components;

public partial class CopyToClipboard : IAsyncDisposable
{
    private IJSObjectReference? _jsModule;

    [Parameter]
    public string? Class { get; set; }

    [Parameter]
    public bool DisableTopMargin { get; set; }

    [Parameter]
    public bool FullWidth { get; set; }

    [Inject]
    public IJSRuntime JSRuntime { get; set; } = null!;

    [Parameter]
    public string? Label { get; set; }

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    [Parameter]
    public string? Style { get; set; }

    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public bool Underline { get; set; } = true;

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
            Snackbar.HandleException(ex);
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
            Snackbar.Add("Could not copy to the clipboard.", Severity.Error);
        }
    }
}
