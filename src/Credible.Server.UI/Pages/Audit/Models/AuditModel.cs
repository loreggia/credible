using Credible.Shared.Models.Audit;

namespace Credible.Server.UI.Pages.Audit.Models;

public class AuditModel
{
    public AuditModel(AuditListItem item)
    {
        Item = item;
    }

    public AuditListItem Item { get; set; }
    public bool ShowDetails { get; set; }
}
