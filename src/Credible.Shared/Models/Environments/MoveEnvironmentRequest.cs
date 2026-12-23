namespace Credible.Shared.Models.Environments;

/// <summary>
/// Moves an environment in the order they're listed in.
/// </summary>
/// <param name="Uid">The environment's uid.</param>
/// <param name="Offset">How many places it moves: up if negative, down if positive. It stops at either end.</param>
public sealed record MoveEnvironmentRequest(Guid Uid, int Offset);
