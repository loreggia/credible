using Credible.Shared.Models.Environments;

namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// An environment, e.g. <c>staging</c>, that secret values can be overridden for.
/// </summary>
public class EnvironmentEntity : Entity
{
    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(EnvironmentNames.MaxLength)]
    public string Name { get; set; } = null!;

    /// <summary>
    /// The upper-case <see cref="Name"/>, which is unique: names are unique ignoring case on every database provider.
    /// </summary>
    [HideInAudit]
    [MaxLength(EnvironmentNames.MaxLength)]
    public string NormalizedName { get; set; } = null!;

    /// <summary>
    /// The secret values overridden for this environment.
    /// </summary>
    public List<SecretValueEntity> SecretValues { get; set; } = [];

    public List<SecretValueVersionEntity> SecretValueVersions { get; set; } = [];

    /// <summary>
    /// Where the environment is listed: lower comes first, ties are sorted by name.
    /// </summary>
    public int SortOrder { get; set; }

    public static string Normalize(string name) => name.ToUpperInvariant();
}
