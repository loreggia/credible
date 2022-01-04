using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Credible.Server.ViewModels;

public class LogoutViewModel
{
    [BindNever]
    public string RequestId { get; set; } = string.Empty;
}