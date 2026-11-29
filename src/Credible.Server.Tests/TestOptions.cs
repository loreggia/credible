using Microsoft.Extensions.Options;

namespace Credible.Server.Tests;

/// <summary>
/// Options with a fixed value, for classes that read them through <see cref="IOptionsMonitor{TOptions}"/> or
/// <see cref="IOptionsSnapshot{TOptions}"/>.
/// </summary>
/// <typeparam name="TOptions">The options class.</typeparam>
public sealed class TestOptions<TOptions>(TOptions value) : IOptionsMonitor<TOptions>, IOptionsSnapshot<TOptions>
    where TOptions : class
{
    public TOptions CurrentValue => value;

    public TOptions Value => value;

    public TOptions Get(string? name) => value;

    public IDisposable? OnChange(Action<TOptions, string?> listener) => null;
}
