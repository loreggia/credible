namespace Credible.Shared.Models.Home;

/// <summary>
/// Asks for the latest changes to what's managed in the UI, newest first.
/// </summary>
public sealed record RecentChangesRequest
{
    /// <summary>
    /// The most changes to return.
    /// </summary>
    public int Count { get; init; } = 5;
}
