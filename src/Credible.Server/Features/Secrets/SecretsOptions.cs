namespace Credible.Server.Features.Secrets;

public class SecretsOptions
{
    public const string Section = "Credible:Secrets";

    /// <summary>
    /// The largest file a file secret can hold, per environment, in bytes. 5 MiB by default.
    /// </summary>
    [Range(1, long.MaxValue)]
    public long MaxFileSize { get; set; } = 1024 * 1024 * 5;

    /// <summary>
    /// How many versions are kept of a secret's default value and of each override, the current one included; 0 keeps
    /// all. Older ones are removed by <see cref="Jobs.SecretVersionCleanupJob"/>. 20 by default.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int MaxVersions { get; set; } = 20;
}
