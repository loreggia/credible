namespace Credible.Server.Areas.Identity.ViewModels;

/// <summary>
/// The device flow's verification page: the form for the user code, or the application that asked for it.
/// </summary>
public class VerifyViewModel
{
    public string ApplicationName { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    /// <summary>
    /// The user code; empty while the page asks for it.
    /// </summary>
    public string UserCode { get; set; } = string.Empty;

    /// <summary>
    /// Why the code can't be used, e.g. it has expired.
    /// </summary>
    public string? Error { get; set; }
}
