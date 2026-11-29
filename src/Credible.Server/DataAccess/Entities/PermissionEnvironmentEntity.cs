namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// An environment a folder permission is limited to. A permission without any counts for every environment.
/// </summary>
public class PermissionEnvironmentEntity
{
    public EnvironmentEntity Environment { get; set; } = null!;

    public long EnvironmentId { get; set; }

    public PermissionEntity Permission { get; set; } = null!;

    public long PermissionId { get; set; }
}
