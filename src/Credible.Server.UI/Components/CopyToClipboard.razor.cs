using Microsoft.JSInterop;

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
        _jsModule = await JSRuntime.InvokeAsync<IJSObjectReference>("import", "./js/components/CopyToClipboard.js");
    }

    private async Task OnCopy()
    {
        if (!string.IsNullOrEmpty(Text))
        {
            await _jsModule!.InvokeVoidAsync("copyToClipboard", Text);
        }
    }
}
