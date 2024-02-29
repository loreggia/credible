namespace Credible.Server.Infrastructure;

public class HttpOptions
{
    public const string Section = "Credible:Http";

    public bool EnableHsts { get; set; } = true;
    public bool EnableHttpsRedirection { get; set; } = true;
}
