namespace Credible.Server.DataAccess;

/// <summary>
/// Changes of entities of this type aren't written to the audit log, e.g. because their values must not be copied
/// there.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ExcludeFromAuditAttribute : Attribute;
