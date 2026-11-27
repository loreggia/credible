namespace Credible.Server.DataAccess;

/// <summary>
/// Keeps data out of the audit log, e.g. because it must not be copied there. On an entity type: its changes aren't
/// logged at all. On a property: the change is logged, but its values are replaced by
/// <see cref="AuditRedaction.RedactedValue"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public sealed class ExcludeFromAuditAttribute : Attribute;
