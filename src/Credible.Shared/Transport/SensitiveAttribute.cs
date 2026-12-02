namespace Credible.Shared.Transport;

/// <summary>
/// Marks a property of a request or response DTO that holds a sensitive value, e.g. a secret's value. With a transport
/// session (<see cref="TransportProtocol.SessionHeader"/>) it's sent sealed (<see cref="TransportProtocol.SealedProperty"/>),
/// so proxies that log or inspect bodies can't read it, and the server refuses it in plain text. In <c>Required</c>
/// mode the server also refuses calls without a session that would send or receive it.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SensitiveAttribute : Attribute;
