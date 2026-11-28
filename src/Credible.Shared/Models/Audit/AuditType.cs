namespace Credible.Shared.Models.Audit;

public enum AuditType
{
    None = 0,
    Create = 1,
    Update = 2,
    Delete = 3,
    Login = 4,

    /// <summary>
    /// An old version of a secret's value was read.
    /// </summary>
    Read = 5,
}
