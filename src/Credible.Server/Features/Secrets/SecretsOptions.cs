namespace Credible.Server.Features.Secrets;

public class SecretsOptions
{
    public const string Section = "Credible:Secrets";

    /// <summary>
    /// The largest file a file secret can hold, per environment, in bytes. 5 MiB by default.
    /// </summary>
    [Range(1, long.MaxValue)]
    public long MaxFileSize { get; set; } = 1024 * 1024 * 5;
}
