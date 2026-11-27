namespace Credible.Server.Tests;

/// <summary>
/// A clock that only moves when the test moves it.
/// </summary>
public class TestTimeProvider : TimeProvider
{
    /// <summary>
    /// The current time; starts at the real current time.
    /// </summary>
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => Now;
}
