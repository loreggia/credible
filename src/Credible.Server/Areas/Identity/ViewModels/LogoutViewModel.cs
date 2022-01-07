using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Credible.Server.Areas.Identity.ViewModels;

public class LogoutViewModel
{
    [BindNever]
    public string RequestId { get; set; } = string.Empty;
}
