using Credible.Server.UI.Pages.Transforms.Models;
using Credible.Shared.Models.Transforms;

namespace Credible.Server.UI.Pages.Transforms.Components;

public partial class EditTransformStep
{
    [Parameter]
    [EditorRequired]
    public List<TransformHandlerListItem> Handlers { get; set; } = null!;

    [Parameter]
    [EditorRequired]
    public TransformStep Step { get; set; } = null!;
}
