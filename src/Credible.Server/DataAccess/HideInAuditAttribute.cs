namespace Credible.Server.DataAccess;

/// <summary>
/// Leaves a property out of the entries the audit log shows, because it says nothing to a reader, e.g. a normalized copy
/// of a name. Its changes are still recorded; to keep a value out of the log, use
/// <see cref="ExcludeFromAuditAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class HideInAuditAttribute : Attribute;
